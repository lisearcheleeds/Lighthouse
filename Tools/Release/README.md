# Release

How to publish a version of the packages. The scripts in this folder need Node.js 18 or later and Git, but no Unity.

1. `node Tools/Release/set-version.js 1.2.0` writes the version into all `package.json` files and READMEs.
   `Tools/DocsCheck` reports a place that was forgotten.
2. Describe the version in [CHANGELOG.md](../../CHANGELOG.md). Changes that can affect a product come first.
3. Run [Tools/Tests](../Tests/README.md), [Tools/DocsCheck](../DocsCheck/README.md) and [Tools/InstallCheck](../InstallCheck/README.md).
4. Merge into `master` and push the tag `v1.2.0`. The Git URLs of the READMEs and OpenUPM use this tag.
5. `node Tools/Release/unitypackages.js <folder> v1.2.0` makes the `.unitypackage` files: one for every package, and
   `LighthouseAll.unitypackage`. They are made from the files of the tag, so it does not matter what is checked out.
   `UNITYPACKAGE=<folder>/LighthouseAll.unitypackage Tools/InstallCheck/install-check.sh assets` imports the last one into an empty project.
6. Create the GitHub release for the tag, with the text of the changelog and the `.unitypackage` files.
7. OpenUPM builds the packages from the tag by itself. Check that the version appears on the
   [package page](https://openupm.com/packages/com.lisearcheleeds.lighthouse/).
8. Set the tag in the `manifest.json` of [LighthouseSample](https://github.com/lisearcheleeds/LighthouseSample) and
   [LighthouseQuickPackage](https://github.com/lisearcheleeds/LighthouseQuickPackage).
