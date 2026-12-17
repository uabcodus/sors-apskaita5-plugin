# Signing setup (SignPath Foundation)

One-time setup to get release builds signed for free. The workflow and artifact configurations
are already in this repository; what is left happens on github.com and signpath.io.

Until the `SIGNPATH_ORGANIZATION_ID` variable of step 4 exists, the workflow skips signing and
publishes unsigned files.

## 1. Before applying

- The repository is public on GitHub (`uabcodus/sors-apskaita5-plugin`) with the MIT `LICENSE`.
- `README.md` carries the **Code signing policy** section (SignPath attribution, team roles,
  privacy statement). Check the roles name the right people before applying.
- Everyone with write access has two-factor authentication on GitHub.
- The `ci` workflow is green on `master`, so SignPath can see the project builds from source.

## 2. Apply

Apply for an open-source project at <https://signpath.org> (the "Apply" form). Describe the
project as an invoice import plugin for the open-source accounting program Apskaita5, link the
repository and the README's code signing policy.

**This is not instant.** SignPath Foundation reviews every application by hand. Expect days to a
few weeks, and they may ask for changes to the README or the repository first.

## 3. After approval (in SignPath)

SignPath sets up an organization and a project for the repository. In the SignPath web app:

1. **Project → Repository / Trusted build system:** link the GitHub repository and install the
   SignPath GitHub app on it when asked. This is how SignPath verifies that an artifact was built
   by this repository's workflow.
2. **Artifact configurations:** create two, with these slugs and the XML from this repository:
   - `plugin-dll` ← `.signpath/artifact-configurations/plugin-dll.xml`
   - `installer` ← `.signpath/artifact-configurations/installer.xml`
3. **Signing policies:** the project has `test-signing` and `release-signing`. Check their slugs
   match the workflow; release-signing requests wait for an approver.
4. **Users → CI user:** create a user for GitHub Actions with submitter rights on both policies and
   copy its **API token**.
5. Note the **organization ID** (shown in the organization settings) and the **project slug**.

## 4. GitHub repository settings

Settings → Secrets and variables → Actions:

| Kind     | Name                       | Value                       |
| -------- | -------------------------- | --------------------------- |
| Secret   | `SIGNPATH_API_TOKEN`       | the CI user's API token     |
| Variable | `SIGNPATH_ORGANIZATION_ID` | the SignPath organization ID |
| Variable | `SIGNPATH_PROJECT_SLUG`    | the SignPath project slug   |

## 5. Test, then release

1. **Test signing:** Actions → `release` → *Run workflow* with any version. It signs with the
   `test-signing` policy (a test certificate Windows does not trust) and keeps the files as
   workflow artifacts. This proves the whole chain works.
2. **Release:** `git tag v1.0.0 && git push origin v1.0.0`. The workflow signs the DLL, builds
   the installer around it and signs that too. Each of the two signing requests waits for an
   approver in SignPath, so approve both. The workflow then verifies the signatures and publishes a
   GitHub release with `sors-apskaita5-plugin-1.0.0.exe` and `A5Plugin.dll`. The sors docs link to
   the latest release.

## Notes

- The certificate belongs to SignPath Foundation, so Windows shows **SignPath Foundation** as the
  publisher, not sors.
- A new signature does not guarantee a SmartScreen-free first run: SmartScreen also weighs how
  often a file has been downloaded. It improves as the release is used.
- The uninstaller Inno Setup writes at install time is not signed in CI builds.
