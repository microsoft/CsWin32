# Contributing

This project has adopted the [Microsoft Open Source Code of
Conduct](https://opensource.microsoft.com/codeofconduct/).
For more information see the [Code of Conduct
FAQ](https://opensource.microsoft.com/codeofconduct/faq/) or
contact [opencode@microsoft.com](mailto:opencode@microsoft.com)
with any additional questions or comments.

## Best practices

* Use Windows PowerShell or [PowerShell Core][pwsh] (including on Linux/OSX) to run .ps1 scripts.
  Some scripts set environment variables to help you, but they are only retained if you use PowerShell as your shell.

## Prerequisites

All dependencies can be installed by running the `init.ps1` script at the root of the repository
using Windows PowerShell or [PowerShell Core][pwsh] (on any OS).
Some dependencies installed by `init.ps1` may only be discoverable from the same command line environment the init script was run from due to environment variables, so be sure to launch Visual Studio or build the repo from that same environment.
Alternatively, run `init.ps1 -InstallLocality Machine` (which may require elevation) in order to install dependencies at machine-wide locations so Visual Studio and builds work everywhere.

The only prerequisite for building, testing, and deploying from this repository
is the [.NET SDK](https://get.dot.net/).
You should install the version specified in `global.json` or a later version within
the same major.minor.Bxx "hundreds" band.
For example if 2.2.300 is specified, you may install 2.2.300, 2.2.301, or 2.2.310
while the 2.2.400 version would not be considered compatible by .NET SDK.
See [.NET Core Versioning](https://learn.microsoft.com/dotnet/core/versions/) for more information.

## Package restore

The easiest way to restore packages may be to run `init.ps1` which automatically authenticates
to the feeds that packages for this repo come from, if any.
`dotnet restore` or `nuget restore` also work but may require extra steps to authenticate to any applicable feeds.

The root `nuget.config` uses the Azure Artifacts `msft_consumption` feed for managed
developer environments and internal Azure Pipelines, where direct nuget.org access
may be blocked. Keep that configuration for these environments.

Community CI workflows (build/test, doc validation, and Copilot setup) on GitHub-hosted
runners instead copy `.github/nuget.config` over the root configuration before running
`init.ps1`. That configuration restores directly from nuget.org, anonymously,
so public PRs (including Renovate PRs and forks) do not need an internal pipeline to
save new upstream package versions first. Replacing the root configuration also covers
tool restore, MSBuild SDK resolution, and implicit restores during build and test;
changing only the initial `dotnet restore` source would not cover those later operations.
Integration tests copied outside the repository already use their own nuget.org configuration.
These workflows also set `EnableMicroBuild=false` to exclude internal MicroBuild tooling.
Managed development and internal CI retain MicroBuild by default.

External contributors with direct nuget.org access can use the same configuration locally:

```pwsh
Copy-Item .github/nuget.config nuget.config -Force
$env:EnableMicroBuild = 'false'
./init.ps1 -NoNuGetCredProvider
```

Do not commit the overwritten root configuration. Restore its original contents before
committing or switching back to a managed environment.

## Building

This repository can be built on Windows, Linux, and OSX.

Building, testing, and packing this repository can be done by using the standard dotnet CLI commands (e.g. `dotnet build`, `dotnet test`, `dotnet pack`, etc.).

## Parsing the metadata

The win32metadata has [these little "gems"](https://github.com/microsoft/win32metadata/blob/main/docs/projections.md) that CsWin32 should consider consuming to improve the quality of the generated APIs.
When we identify a gem that we should support but do not yet support, file [an issue with a `metadata gem` label](https://github.com/microsoft/CsWin32/issues?q=is%3Aissue+is%3Aopen+label%3A%22metadata+gem%22).

## Updating the win32metadata version

To consume a newer [win32metadata](https://github.com/microsoft/win32metadata) release, update the `MetadataVersion` (and, when a new WDK metadata package ships, `WDKMetadataVersion`) property in `Directory.Packages.props`.

GitHub Actions restores these packages directly from nuget.org. Push the version update
and let the public PR checks build and test it; no Azure Pipelines run is needed before merging.

Managed developer environments and internal CI still restore from the `msft_consumption`
feed (`azure-public/vside`), which pulls packages from nuget.org via an upstream source.
A new version is **not** available anonymously until a feed **Collaborator/Contributor**
has pulled it through. Reader-only restores can fail with `NU1102` until then.

After merging, trusted `main` CI authenticates to the feed and saves new upstream
versions. Internal builds must not be queued against PR or Renovate branches just to
populate the feed. If a managed developer needs a version before it is saved, a feed
Collaborator can pull it through without executing the PR's build code.

Azure Artifacts can take [3-6 hours to discover a newly published nuget.org package](https://learn.microsoft.com/azure/devops/artifacts/concepts/upstream-sources#upstream-sources-health-status).
If trusted CI fails with `NU1102` despite the package being on nuget.org, wait for upstream
discovery before retrying the `main` build. This delay does not affect public PR validation.

To confirm that a version has been saved to the feed:

```pwsh
$idx = Invoke-RestMethod "https://pkgs.dev.azure.com/azure-public/vside/_packaging/msft_consumption/nuget/v3/flat2/microsoft.windows.sdk.win32metadata/index.json"
$idx.versions | Where-Object { $_ -like '<new-version>*' }
```

Build and run the tests (`dotnet test --filter "TestCategory!=RequiresHardware"`) and
fix any regressions before opening the PR, using the configuration appropriate for your environment.

[pwsh]: https://learn.microsoft.com/powershell/scripting/install/installing-powershell

## Releases

Use `nbgv tag` to create a tag for a particular commit that you mean to release.
[Learn more about `nbgv` and its `tag` and `prepare-release` commands](https://dotnet.github.io/Nerdbank.GitVersioning/docs/nbgv-cli.html).

Push the tag.

### GitHub Actions

When your repo is hosted by GitHub and you are using GitHub Actions, you should create a GitHub Release using the standard GitHub UI.
Having previously used `nbgv tag` and pushing the tag will help you identify the precise commit and name to use for this release.

After publishing the release, the `.github/workflows/release.yml` workflow will be automatically triggered, which will:

1. Find the most recent `.github/workflows/build.yml` GitHub workflow run of the tagged release.
1. Upload the `deployables` artifact from that workflow run to your GitHub Release.
1. If you have `NUGET_API_KEY` defined as a secret variable for your repo or org, any nuget packages in the `deployables` artifact will be pushed to nuget.org.

### Azure Pipelines

When your repo builds with Azure Pipelines, use the `azure-pipelines/release.yml` pipeline.
Trigger the pipeline by adding the `auto-release` tag on a run of your main `azure-pipelines.yml` pipeline.

## Tutorial and API documentation

API and hand-written docs are found under the `docfx/` directory and are built by [docfx](https://dotnet.github.io/docfx/).

You can make changes and host the site locally to preview them by switching to that directory and running the `dotnet docfx --serve` command.
After making a change, you can rebuild the docs site while the localhost server is running by running `dotnet docfx` again from a separate terminal.

The `.github/workflows/docs.yml` GitHub Actions workflow publishes the content of these docs to github.io if the workflow itself and [GitHub Pages is enabled for your repository](https://docs.github.com/en/pages/quickstart).

## Updating dependencies

This repo uses Renovate to keep dependencies current.
Configuration is in the `.github/renovate.json` file.
[Learn more about configuring Renovate](https://docs.renovatebot.com/configuration-options/).

When changing the renovate.json file, follow [these validation steps](https://docs.renovatebot.com/config-validation/).

Renovate PRs use the same anonymous GitHub Actions validation as other PRs, without
Azure Artifacts cache-miss retries or privileged Azure Pipelines runs.
Renovate also looks up NuGet updates on nuget.org rather than waiting for versions to
appear in the consumption feed.

For callers that still use Azure Artifacts, `init.ps1 -RestoreRetryCount 10` retries
package and tool restores up to 10 times, with 60 seconds between attempts, only when
the feed reports `No local versions of package`. Other errors fail immediately.
This optional retry window does not grant upstream-saving permissions or replace the
upstream discovery wait described above.

Run `./test/Restore.Tests.ps1` with PowerShell to exercise the retry behavior without restoring packages or installing test dependencies. These regression checks also run in the Windows and Linux build jobs.

If Renovate is not creating pull requests when you expect it to, check that the [Renovate GitHub App](https://github.com/apps/renovate) is configured for your account or repo.

## CI administration

Require the GitHub Actions `✅ Validate` check for PRs, not an internal Azure Pipelines
check. Keep the workflows on GitHub-hosted runners with no internal feed credentials.
Normal `pull_request` events run the validation, including for draft PRs; do not use
`pull_request_target` to execute PR code with privileged credentials.

For internal Azure Pipelines, keep CI trigger overrides restricted to `main` and
disable PR validation in the pipeline UI as well as in YAML. Restrict access to internal
service connections, agent pools, and manual runs to trusted maintainers, and use
protected-resource branch-control checks for `refs/heads/main` where supported.
YAML trigger filters alone do not prevent someone from manually queuing another branch.
Official builds and release publishing remain in Azure Pipelines; this change does
not move signing or publication credentials into GitHub Actions.
GitHub build artifacts are unsigned community/test outputs, not the input to official
releases. The published-docs workflow retains the consumption-feed configuration;
the public configuration is for community CI, not production publishing.

When a public Azure DevOps project becomes private, its feeds require authentication
([public-project retirement guidance](https://learn.microsoft.com/azure/devops/organizations/projects/public-projects-retirement)).
Public PR validation must not depend on those feeds. Internal CI and developers retain
authenticated feed access; publishing workflows that consume the feed need their own
appropriately scoped authentication before anonymous access is removed.

## Merging latest from Library.Template

### Maintaining your repo based on this template

The best way to keep your repo in sync with Library.Template's evolving features and best practices is to periodically merge the template into your repo:

```ps1
git fetch
git checkout origin/main
./tools/MergeFrom-Template.ps1
# resolve any conflicts, then commit the merge commit.
git push origin -u HEAD
```
