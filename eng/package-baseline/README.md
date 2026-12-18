# Package validation baseline

This folder holds the packages of the latest release. Package validation compares every packed package with its released version here, so the build fails on a change that would break code compiled against that release (ADR 0004).

The packages are kept in the repository because they are not published to nuget.org.

## After a release

1. Download the `.nupkg` files of the release (not the `.snupkg` files) into this folder, for example with `gh release download vX.Y.Z --pattern "*.nupkg" --dir eng/package-baseline`.
2. Delete the packages of the previous release.
3. Set `SortimentPackageBaselineVersion` in `src/Directory.Build.props` to the new version.

## Intentional breaking changes

Until 1.0, a minor version may break the public API. To accept a breaking change, generate a suppression file for the package with `dotnet pack -p:ApiCompatGenerateSuppressionFile=true`, commit it with the change, and say in the pull request what breaks. The suppression file is deleted when the baseline moves to the release that contains the change.
