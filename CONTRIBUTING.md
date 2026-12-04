# Contributing

`main` is protected: no direct pushes, every change goes through a pull request with green checks and 1 approval.

1. Pull the latest `main`, then create a short-lived branch (`feature/...`, `fix/...`, `chore/...`).
2. Commit small steps. Check `git config user.name` and `user.email` first.
3. After changing any package, run `dotnet restore --force-evaluate` and commit the updated `packages.lock.json`.
   CI restores in locked mode and fails with `NU1004` if a lock file is incomplete.
4. Fix warnings, never suppress them: warnings are errors in this repo.
5. Run `dotnet test` before pushing.
6. Push and open a pull request. **Set the base repository to `maryammustafa05/Community_Complaints`**
   (this repo is a fork, and GitHub suggests another one by default).
7. Wait for all checks to be green and for 1 approval from a teammate, then merge.

Fixing one of the known bugs: remove `Explicit = true` from its test in `KnownBugTests.cs` and fix the app in the same PR.
