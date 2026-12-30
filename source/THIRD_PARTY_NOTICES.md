# Third-party notices

The reference library and synthetic console demonstration use only the .NET 10 standard platform libraries. No platform, third-party library, test runner or binary is redistributed here.

Optional test development dependencies are independently installed, and their original licenses apply:
- xUnit 2.9.3 — Apache-2.0 ([license](https://licenses.nuget.org/Apache-2.0)).
- xUnit VS runner 3.1.0 — Apache-2.0 ([license](https://licenses.nuget.org/Apache-2.0)). The runner is adapted from the original full project's 3.1.4 to permit a local isolated test against an already available runner. Original selected test source is unchanged.
- Microsoft.NET.Test.Sdk 17.14.1 — MIT ([license](https://licenses.nuget.org/MIT)).

All 13 resolved direct/transitive test package versions and their declared licenses/metadata are listed in TEST_DEPENDENCIES.json. One older `xunit.abstractions` package supplies a license URL rather than a modern SPDX expression; its original URL is preserved. The test lock file records resolved versions and hashes. All resolved transitive dependencies retain their respective licenses. This source-only subset does not distribute test packages or executable artifacts. A future binary distribution must collect applicable notices and check rights independently before redistribution. No agent/model provider code or executable, proprietary service integration, or external UI framework is included.
