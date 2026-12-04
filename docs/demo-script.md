# Demo script (about 12 minutes)

Rehearse once on a throwaway branch. Have the Actions tab open.

## 1. A broken rule turns CI red (3 min)
1. Branch `demo/break-title`. In `CommunityComplaints/Services/ComplaintRules.cs` change `TitleMinLength` from `5` to `15`.
2. Push and open a PR into `main`.
3. Show **Unit tests** going red, the failing title-boundary test on the run summary and the PR, and the disabled merge button.

## 2. Fix it, CI turns green (2 min)
1. Revert the change and push.
2. Show all checks green and the merge button unlocked (needs 1 approval).

## 3. Fix a planted bug live (4 min)
1. Open `tests/CommunityComplaints.IntegrationTests/KnownBugTests.cs`; pick Bug 3 (anyone can register as Staff).
2. Remove `Explicit = true` from its test, push: **Integration tests** goes red, so the bug is real.
3. Fix the app so the registration form cannot create Staff accounts, push: it goes green.

## 4. Show the evidence (3 min)
- Run summary: test results and the coverage report (minimum enforced in the `Coverage report` job).
- Test report job: per-test results.
- After merging a demo-safe change to `main`: the CD run, the image tagged with the commit SHA in `ghcr.io`, and the staging smoke test.

Rollback talking point: Actions > CD > Run workflow > earlier commit SHA.

## Direct push is refused
Try `git push origin main` from a clone: GitHub rejects it (branch protection).
