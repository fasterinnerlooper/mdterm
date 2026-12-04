# Pull requests

The owner reviews by deciding, not by reading prose. They already know the intent from the conversation that produced the PR, and they don't take the description on trust. Write only what they don't know, and back every claim with evidence.

## Body

Follow `.github/pull_request_template.md`. No "What/How/Testing" essay.

- **One line** on what changed. The diff shows how.
- **Decisions made without you**: one checkbox per choice that wasn't explicitly agreed (defaults, limits, edge-case behaviour, scope cut). Ticking them *is* the owner's sign-off, so keep them few and real: about five at most, merged or cut when there are more. A dozen boxes get ticked by reflex. Leave every box unticked; ticking is the owner's act. Write "None." if there are none. Never write "BREAKING CHANGE" in a decision: kept decisions go into the squash commit body, where release-please would read it as a major bump.
- **Hurdles**: what broke or surprised and what was done about it, however small. Each with evidence (test name, command and output).
- **Risks**: how the owner would notice each one in use, then the evidence or "unverified". If a risk is cheap to verify or fix, do that before opening the PR and move it to Hurdles. Don't list it.
- **Try it**: one command that shows the change working.

Every claim cites a test, a command result, or the word "unverified". Short beats complete.

## Inline self-review

Right after opening the PR, post one review (event `COMMENT`) with inline comments on the diff lines that carry each decision, hurdle fix and risk. The owner reads these next to the code instead of the body. Each comment: why the line is like this, and what to check, in at most three sentences. Don't restate what the code does. Label each one with its body section: **Decision**, **Hurdle** or **Risk**.

```bash
gh api repos/{owner}/{repo}/pulls/<n>/reviews --input review.json
# review.json: {"event":"COMMENT","body":"…","comments":[{"path":"File.cs","line":42,"side":"RIGHT","body":"…"}]}
```

`line` is the line number in the PR's head version of the file and must fall inside a diff hunk.

## Merging

Never merge. The owner ticks the decisions they keep and comments `/approve`, optionally followed by a note. `.github/workflows/approve-command.yml` then squash-merges once every box is ticked and CI is green. The commit subject is the PR title, so the title carries the conventional-commit type and any `!` for breaking changes. The body records the kept decisions and the note.

A decision the owner wants changed stays unticked and gets a comment; treat that comment as a change request. After pushing a fix, update the decision's wording and reply on its inline note.
