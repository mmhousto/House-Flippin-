# Continuous Integration

Every pull request into `main` runs `.github/workflows/pr-checks.yml`.

| Check | What it does | Needs a Unity license? | Required to merge? |
|---|---|---|---|
| **Core tests** | Builds `Assets/Scripts/Core` and runs the NUnit tests in `Assets/Tests/EditMode` with .NET 8 | No | Yes |
| **Unity project check** | Missing or orphan `.meta` files, duplicate GUIDs, merge-conflict markers, files over GitHub's 100 MB limit | No | Yes |
| **Unity tests** | Opens the project in Unity with GameCI and runs all EditMode and PlayMode tests | Yes | No, until you set it up (below) |

## Protecting `main` (one-time setup)

The ruleset is in `.github/rulesets/protect-main.json`. It:
- makes changes to `main` go through a pull request, with no approvals needed, since you're a solo developer;
- requires **Core tests** and **Unity project check** to pass;
- blocks force-pushes and deletion of `main`;
- **puts repository admins (you) on the bypass list.** You can merge a PR before its checks pass, or push straight to `main`, when you need to.

To turn it on:
1. Download `.github/rulesets/protect-main.json`.
2. In GitHub, go to **Settings → Rules → Rulesets → New ruleset → Import a ruleset**, and choose the file.
3. Check that **Enforcement status** is **Active**, then click **Create**.

When you merge a PR whose checks haven't passed, GitHub shows a **"Merge without waiting for requirements to be met (bypass rules)"** checkbox. Tick it to merge anyway.

## Running the tests yourself

**In Unity:** Window → General → Test Runner → EditMode → Run All.

**Without Unity** (any machine with the [.NET 8 SDK](https://dotnet.microsoft.com/download)):

```bash
dotnet test CI/CoreTests/CoreTests.csproj
```

```bash
python3 .github/scripts/check_unity_project.py
```

## Writing testable code

Put game *rules* in `Assets/Scripts/Core`: progression, scoring, timers, save data, tuning numbers.
That assembly (`HouseFlippin.Core.asmdef`) has **no UnityEngine reference**, which is why its tests run without a license. MonoBehaviours in `Assets/Scripts` call into it.
Add tests next to the existing ones in `Assets/Tests/EditMode`. Both Unity and `dotnet test` pick them up automatically.
Stick to C# 9 features, which is what Unity compiles. The test project enforces this.

Tests that need scenes, physics or MonoBehaviours go in a PlayMode test assembly (`Assets/Tests/PlayMode`). They run in the **Unity tests** job.

## Turning on the Unity tests job

1. Get a Unity license file. Follow GameCI's activation guide: <https://game.ci/docs/github/activation>. A free Personal license works.
2. In GitHub, go to **Settings → Secrets and variables → Actions → New repository secret** and add:
   - `UNITY_LICENSE`: the full contents of the `.ulf` file
   - `UNITY_EMAIL`: your Unity account email
   - `UNITY_PASSWORD`: your Unity account password
3. **Editor version:** GameCI publishes Docker images some time after each Unity release. As of December 2026 the newest image is `6000.6.0f1`, and there isn't one for this project's `6000.7.1f1` yet. Until there is, either:
   - wait, and the job will use `ProjectVersion.txt` automatically once the image exists; or
   - under **Settings → Secrets and variables → Actions → Variables**, add `UNITY_CI_VERSION` with a version GameCI supports. Opening a project in an older editor can cause import differences, so treat those results with care.
4. Once the job passes, add **Unity tests** to the ruleset's required status checks.

## Security notes

- The workflow uses `pull_request`, not `pull_request_target`. Pull requests from forks of this public repo can't read your secrets. For them, the Unity job skips with a warning.
- Third-party actions are pinned to full commit SHAs, so a moved tag can't change what runs.
- The default token is read-only. Only the Unity job gets `checks: write`, which it needs to post its test report.
