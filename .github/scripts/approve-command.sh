#!/usr/bin/env bash
# Handles an "/approve [optional note]" PR comment from the repository owner.
#
# The sign-off is ticking the PR's decision boxes; /approve then merges (squash) only when:
#   - the PR is open and not a draft;
#   - every task-list box in the PR body is ticked;
#   - the squash commit body would contain no BREAKING CHANGE marker (use "!" in the PR title);
#   - every check on the PR has passed (waits up to WAIT_MINUTES for pending ones);
#   - the head commit hasn't moved since the command was read.
# The squash commit body records the kept decisions and the optional note.
#
# Just before merging it sets the "approve" commit status on the head commit. The main ruleset
# requires that status, so the merge button stays blocked until /approve has done its checks.
#
# Env: REPO, PR, COMMENT, COMMENT_ID, MERGE_TOKEN (merges, so release workflows fire),
#      BOT_TOKEN (comments/reactions), WAIT_MINUTES (default 40; macOS x64 runners can queue for a while),
#      MERGE_ATTEMPTS / MERGE_RETRY_SECONDS (default 4 / 5; retries while the ruleset catches up),
#      DRY_RUN=1 to print instead of comment/react/merge (reads still need GH_TOKEN or gh auth).
set -euo pipefail

: "${REPO:?}" "${PR:?}" "${COMMENT:?}"
WAIT_MINUTES="${WAIT_MINUTES:-40}"
DRY_RUN="${DRY_RUN:-0}"

react() {
  if [[ "$DRY_RUN" == 1 ]]; then echo "[dry-run] react: $1"; return 0; fi
  [[ -n "${COMMENT_ID:-}" ]] || return 0
  GH_TOKEN="$BOT_TOKEN" gh api -X POST "repos/$REPO/issues/comments/$COMMENT_ID/reactions" \
    -f content="$1" > /dev/null || true
}

refuse() {
  local message="$1"
  echo "::error::${message%%$'\n'*}"
  if [[ "$DRY_RUN" == 1 ]]; then
    printf '[dry-run] would comment:\n%s\n' "$message"
  else
    GH_TOKEN="$BOT_TOKEN" gh pr comment "$PR" --repo "$REPO" --body "**/approve refused.** $message"
    react confused
  fi
  exit 1
}

# The required status this command owns. Set only by this script, with BOT_TOKEN.
STATUS_CONTEXT=approve
set_status() {
  if [[ "$DRY_RUN" == 1 ]]; then echo "[dry-run] status $STATUS_CONTEXT=$1: $2"; return 0; fi
  GH_TOKEN="$BOT_TOKEN" gh api -X POST "repos/$REPO/statuses/$head" \
    -f state="$1" -f context="$STATUS_CONTEXT" -f description="$2" > /dev/null
}

# --- The command itself -------------------------------------------------------------------------
comment="${COMMENT//$'\r'/}"
[[ "$comment" =~ ^/approve([[:space:]]|$) ]] || { echo "Not an /approve command."; exit 0; }
react eyes

note="$(printf '%s' "${comment#/approve}" | tr -s '[:space:]' ' ' | sed -E 's/^ +| +$//g')"

# --- PR state ----------------------------------------------------------------------------------
read -r state draft head < <(gh pr view "$PR" --repo "$REPO" --json state,isDraft,headRefOid \
  --jq '"\(.state) \(.isDraft) \(.headRefOid)"')
[[ "$state" == OPEN ]] || refuse "PR is $state."
[[ "$draft" == false ]] || refuse "PR is still a draft."

title="$(gh pr view "$PR" --repo "$REPO" --json title --jq .title)"
body="$(gh pr view "$PR" --repo "$REPO" --json body --jq .body | tr -d '\r')"

# --- Decisions: every box ticked ---------------------------------------------------------------
unticked="$(grep -E '^[[:space:]]*[-*+] \[ \]' <<< "$body" || true)"
if [[ -n "$unticked" ]]; then
  refuse "These items are still unticked. Tick each one you're keeping; for anything you want changed, comment on it instead of approving.

$unticked"
fi
kept="$(grep -E '^[[:space:]]*[-*+] \[[xX]\]' <<< "$body" | sed -E 's/^[[:space:]]*[-*+] \[[xX]\] */- /' || true)"

# --- Commit body --------------------------------------------------------------------------------
# Neither line can start with a conventional-commit type or footer token ("Reviewer's note" has a
# space), so release-please never splits them into extra commits.
commit_body=""
[[ -z "$note" ]] || commit_body="Reviewer's note: $note"
if [[ -n "$kept" ]]; then
  [[ -z "$commit_body" ]] || commit_body+=$'\n\n'
  commit_body+=$'Decisions kept:\n'"$kept"
fi
# Never send an empty body: GitHub could fall back to its default squash body (the branch's commit list).
[[ -n "$commit_body" ]] || commit_body="Approved via /approve."

# release-please matches BREAKING-CHANGE: anywhere in a commit body, not only as a footer, so a
# stray mention would cut a major release. Breaking changes are declared with "!" in the PR title.
# Its markers are upper-case, so ordinary prose ("a breaking change") is fine.
if grep -qE 'BREAKING[- ]CHANGE' <<< "$commit_body"; then
  refuse "The squash commit body would contain \"BREAKING CHANGE\", which release-please treats as a major bump. Mark breaking changes with \`!\` in the PR title (e.g. \`feat!: …\`) and reword the note or decision."
fi

# --- CI: wait for pending checks, refuse on failures --------------------------------------------
# Our own status is skipped: a failure left by an earlier attempt mustn't block a retry.
checks_jq='.statusCheckRollup[] | select(.context != "'"$STATUS_CONTEXT"'") |
  if .__typename == "CheckRun" then
    if .status != "COMPLETED" then "pending \(.name)"
    elif (.conclusion == "SUCCESS" or .conclusion == "SKIPPED" or .conclusion == "NEUTRAL") then "ok \(.name)"
    else "fail \(.name) (\(.conclusion | ascii_downcase))" end
  else
    if .state == "SUCCESS" then "ok \(.context)"
    elif (.state == "PENDING" or .state == "EXPECTED") then "pending \(.context)"
    else "fail \(.context) (\(.state | ascii_downcase))" end
  end'

deadline=$(( $(date +%s) + WAIT_MINUTES * 60 ))
while :; do
  checks="$(gh pr view "$PR" --repo "$REPO" --json statusCheckRollup --jq "$checks_jq")"
  failed="$(grep '^fail ' <<< "$checks" | sed 's/^fail /- /' || true)"
  [[ -z "$failed" ]] || refuse "Checks failed:
$failed"
  grep -q '^pending ' <<< "$checks" || break
  (( $(date +%s) < deadline )) || refuse "Checks still pending after $WAIT_MINUTES minutes; comment \`/approve\` again once they finish."
  echo "Waiting for: $(grep '^pending ' <<< "$checks" | sed 's/^pending //' | paste -sd, -)"
  sleep 30
done

# --- Merge ----------------------------------------------------------------------------------------
if [[ "$DRY_RUN" == 1 ]]; then
  set_status success "Approved by the owner via /approve"
  printf '[dry-run] would squash-merge #%s at %s as:\n%s (#%s)\n\n%s\n' "$PR" "$head" "$title" "$PR" "$commit_body"
  exit 0
fi

[[ -n "${MERGE_TOKEN:-}" ]] || refuse "The \`MERGE_TOKEN\` secret isn't set. Merges made with the default token don't trigger the release workflow; see CONTRIBUTING.md."

set_status success "Approved by the owner via /approve"

# The ruleset can take a few seconds to see the status just set, and refuses the merge until it
# does. Retry only that refusal; anything else (head moved, token) fails straight away.
MERGE_ATTEMPTS="${MERGE_ATTEMPTS:-4}" MERGE_RETRY_SECONDS="${MERGE_RETRY_SECONDS:-5}"
merged=0
for (( attempt = 1; attempt <= MERGE_ATTEMPTS; attempt++ )); do
  # --match-head-commit: refuse if someone pushed while we were waiting on checks.
  if out="$(GH_TOKEN="$MERGE_TOKEN" gh pr merge "$PR" --repo "$REPO" --squash \
      --subject "$title (#$PR)" --body "$commit_body" --match-head-commit "$head" 2>&1)"; then
    printf '%s\n' "$out"
    merged=1
    break
  fi
  printf '%s\n' "$out" >&2
  grep -q 'base branch policy prohibits the merge' <<< "$out" || break
  if (( attempt < MERGE_ATTEMPTS )); then
    echo "Ruleset hasn't seen the approve status yet; retrying in ${MERGE_RETRY_SECONDS}s ($attempt/$MERGE_ATTEMPTS)."
    sleep "$MERGE_RETRY_SECONDS"
  fi
done
if (( ! merged )); then
  # Withdraw the status, or the merge button would open for this commit without /approve's body.
  set_status failure "Merge failed; comment /approve again" || true
  refuse "\`gh pr merge\` failed (new commits pushed, ruleset still blocking after $MERGE_ATTEMPTS tries, or token lacks access). See the workflow log."
fi
react rocket
