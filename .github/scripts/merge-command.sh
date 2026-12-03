#!/usr/bin/env bash
# Handles a "/merge <summary>" PR comment from the repository owner.
#
# Merges (squash) only when:
#   - the comment carries a summary of at least three words, in the owner's own words;
#   - the PR is open and not a draft;
#   - every task-list box in the PR body is ticked (the "Decisions" list);
#   - every check on the PR has passed (waits up to WAIT_MINUTES for pending ones);
#   - the head commit hasn't moved since the command was read.
# The summary goes into the squash commit body, so history records why the change was accepted.
#
# Env: REPO, PR, COMMENT, COMMENT_ID, MERGE_TOKEN (merges, so release workflows fire),
#      BOT_TOKEN (comments/reactions), WAIT_MINUTES (default 40; macOS x64 runners can queue for a while),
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
    GH_TOKEN="$BOT_TOKEN" gh pr comment "$PR" --repo "$REPO" --body "**/merge refused.** $message"
    react confused
  fi
  exit 1
}

# --- The command itself -------------------------------------------------------------------------
comment="${COMMENT//$'\r'/}"
[[ "$comment" =~ ^/merge([[:space:]]|$) ]] || { echo "Not a /merge command."; exit 0; }
react eyes

summary="$(printf '%s' "${comment#/merge}" | tr -s '[:space:]' ' ' | sed -E 's/^ +| +$//g')"
if (( $(wc -w <<< "$summary") < 3 )); then
  refuse "Add a line in your own words after \`/merge\`: what this changes, or why you're accepting it. It goes into the squash commit."
fi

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
  refuse "These items are still unticked. Tick each one you're keeping; for anything you want changed, comment on it instead of merging.

$unticked"
fi
kept="$(grep -E '^[[:space:]]*[-*+] \[[xX]\]' <<< "$body" | sed -E 's/^[[:space:]]*[-*+] \[[xX]\] */- /' || true)"

# --- CI: wait for pending checks, refuse on failures --------------------------------------------
checks_jq='.statusCheckRollup[] |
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
  (( $(date +%s) < deadline )) || refuse "Checks still pending after $WAIT_MINUTES minutes; comment \`/merge\` again once they finish."
  echo "Waiting for: $(grep '^pending ' <<< "$checks" | sed 's/^pending //' | paste -sd, -)"
  sleep 30
done

# --- Merge ----------------------------------------------------------------------------------------
# "Accepted:" keeps the owner's words from being parsed as a conventional-commit header by
# release-please, which reads commit bodies too.
commit_body="Accepted: $summary"
if [[ -n "$kept" ]]; then
  commit_body+=$'\n\nDecisions kept:\n'"$kept"
fi

if [[ "$DRY_RUN" == 1 ]]; then
  printf '[dry-run] would squash-merge #%s at %s as:\n%s (#%s)\n\n%s\n' "$PR" "$head" "$title" "$PR" "$commit_body"
  exit 0
fi

[[ -n "${MERGE_TOKEN:-}" ]] || refuse "The \`MERGE_TOKEN\` secret isn't set. Merges made with the default token don't trigger the release workflow; see CONTRIBUTING.md."

# --match-head-commit: refuse if someone pushed while we were waiting on checks.
if ! GH_TOKEN="$MERGE_TOKEN" gh pr merge "$PR" --repo "$REPO" --squash \
    --subject "$title (#$PR)" --body "$commit_body" --match-head-commit "$head"; then
  refuse "\`gh pr merge\` failed (new commits pushed, branch out of date, or token lacks access). See the workflow log."
fi
react rocket
