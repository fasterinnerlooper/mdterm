# Contributing to mdterm

Thanks for your interest in contributing.

Before proposing a feature, check the scope line at the top of the [README](README.md): mdterm renders and exits, so interactive features (navigation, search, link following, a built-in pager) won't be accepted.

## Development requirements

- .NET SDK 9.0

## Local development

```bash
dotnet restore
dotnet build MdTerm.csproj -c Release
dotnet test tests/MdTerm.Tests/MdTerm.Tests.csproj -c Release
dotnet run --project MdTerm.csproj -- sample.md
```

## Linting

`.editorconfig` defines the code style; `Directory.Build.props` turns on the `9.0-recommended` analyzers and makes their warnings build errors. CI's `lint` job runs the same check as:

```powershell
dotnet format mdterm.sln --verify-no-changes
```

Drop `--verify-no-changes` to apply the fixes. Run `dotnet format mdterm.sln whitespace`, `style` or `analyzers` to limit it to one pass.

## CI commands

The main CI workflow uses these commands:

```bash
dotnet format mdterm.sln --verify-no-changes
dotnet build MdTerm.csproj -c Release -r <runtime>
dotnet test tests/MdTerm.Tests/MdTerm.Tests.csproj -c Release
```

It validates the project on:

- `win-x64`, `win-arm64`
- `linux-x64`, `linux-arm64`
- `linux-musl-x64`, `linux-musl-arm64` (in an Alpine container)
- `osx-x64`, `osx-arm64`

## Repository layout

- `Cli/` command-line parsing and help output
- `Parsing/` Markdown-to-HTML parsing and table-of-contents generation
- `Rendering/` terminal renderers
- `Fonts/` embedded FIGlet fonts used for heading rendering
- `packaging/` package manifests for release distribution

## Branching and commits

- `main` is the only long-lived branch. Work happens on short-lived branches merged by pull request.
- PRs are squash-merged. The PR title becomes the commit on `main`, so it must follow [Conventional Commits](https://www.conventionalcommits.org/) (enforced by the `PR Title` workflow).
- Types that produce a release: `feat` (minor), `fix`, `perf`, `deps`, `revert` (patch). A `!` after the type or a `BREAKING CHANGE:` footer produces a major bump.
- Types that never produce a release on their own: `docs`, `refactor`, `test`, `build`, `ci`, `style`, `chore`.

## Reviewing and merging

PR bodies follow [the template](.github/pull_request_template.md): decisions to sign off, hurdles hit, risks with evidence, and a command to try. See [CLAUDE.md](CLAUDE.md) for how they're written.

Ticking the decisions you're keeping is the sign-off. Then comment `/approve`, optionally followed by a note. The [Approve command](.github/workflows/approve-command.yml) workflow squash-merges once every box is ticked and every check has passed (it waits up to 40 minutes for pending checks). If a condition isn't met, it replies saying which one.

The squash commit's subject is the PR title. Its body lists the kept decisions and your note (`Reviewer's note: …`). Neither line can be read by release-please as an extra commit. `/approve` refuses if the body would contain "BREAKING CHANGE", because release-please treats that as a major bump wherever it appears; mark breaking changes with `!` in the PR title instead. To set footers such as `Release-As:`, add a `BEGIN_COMMIT_OVERRIDE` … `END_COMMIT_OVERRIDE` block to the PR description; release-please reads it instead of the commit message.

Only the repository owner can trigger it. It needs a `MERGE_TOKEN` repository secret, because merges made with the default `GITHUB_TOKEN` don't trigger the Release workflow. Use a fine-grained personal access token scoped to this repository, with **Contents: read and write** and **Pull requests: read and write**.

The `main` ruleset requires an `approve` commit status from GitHub Actions, which only `/approve` sets, just before it merges. Until then GitHub's merge button is blocked, admins included, so `/approve` is the only way in. To recreate the rule:

```powershell
@'
{"rules":[{"type":"deletion"},{"type":"non_fast_forward"},
 {"type":"required_status_checks","parameters":{"strict_required_status_checks_policy":false,
  "do_not_enforce_on_create":false,"required_status_checks":[{"context":"approve","integration_id":15368}]}}]}
'@ | gh api -X PUT repos/fasterinnerlooper/mdterm/rulesets/28439552 --input -
```

`15368` is the GitHub Actions app, so a status posted with any other token doesn't count.

## Releases

Releases are cut deliberately, not on every merge.

1. Every push to `main` runs [release-please](https://github.com/googleapis/release-please), which keeps an open **Release PR** (`chore(main): release X.Y.Z`). It bumps `<Version>` in `MdTerm.csproj`, updates `CHANGELOG.md`, and `.release-please-manifest.json`.
2. When you want to ship, merge the Release PR. release-please then tags `vX.Y.Z` and creates the GitHub release.
3. The same workflow run builds all four runtimes, uploads the archives to the release, renders the packaging manifests, and publishes to each package manager.

To force a specific version, add a commit with a `Release-As: X.Y.Z` footer.

To republish an existing release (e.g. after fixing a package-manager secret), run the `Release` workflow manually with the tag as input.

### Patching an older version

Only needed if `main` contains unreleasable work and a fix must ship first. Create `release/X.Y` from the `vX.Y.Z` tag, cherry-pick the fix, and run release-please against that branch (`target-branch: release/X.Y`).

## Release packaging

`packaging/` holds templates with `VERSION_PLACEHOLDER` / `SHA256_*_PLACEHOLDER` tokens. `packaging/update-packaging.sh` renders them into a separate output directory during the release; the templates are never committed with real values.

Publishing targets:

- Winget (the first version must be submitted to `microsoft/winget-pkgs` manually; the workflow only updates it)
- Scoop
- Chocolatey
- AUR

Snap packaging only publishes when `SNAPCRAFT_STORE_CREDENTIALS` is configured. Each channel is its own job and is skipped when its secret is absent.
