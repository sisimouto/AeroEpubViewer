# Upgrade notes: .NET Framework 4.7.2 + CefSharp 86 → .NET Framework 4.8.1 + CefSharp 158

This branch was upgraded to the latest versions while keeping the way book content
loads (custom `aeroepub://` scheme) unchanged. Applied on top of branch
`sisimouto-patch-2` (commit 88ca681, including the ReadingState feature).

## Summary of changes

| Item | Before | After |
| ---- | ------ | ----- |
| .NET Framework | 4.7.2 | 4.8.1 (latest, final version of .NET Framework) |
| CefSharp.WinForms / Common | 86.0.241 (Chromium 86) | 158.0.70 (Chromium 158.0.8127.108) |
| cef.redist.x86/x64 packages | 86.0.24 | removed (replaced by `chromiumembeddedframework.runtime.win-*`, pulled automatically by CefSharp 158) |
| SharpCompress | 0.37.2 | 1.0.0 |
| ZstdSharp.Port | 0.8.0 | removed (it was only a transitive dependency of SharpCompress; now resolved automatically) |
| System.Text.Encoding.CodePages | 8.0.0 | 10.0.0 (transitive, resolved automatically) |
| Microsoft.Bcl.AsyncInterfaces / System.Memory / System.Buffers / System.Runtime.CompilerServices.Unsafe / System.Numerics.Vectors / System.Threading.Tasks.Extensions | pinned explicitly | transitive (resolved automatically via `PackageReference`) |
| System.IO.Compression + ZipFile NuGet packages | 4.3.0 | removed (in-box assemblies of .NET Framework 4.8.1 are used instead) |
| System.Resources.Extensions | — | 10.0.16 (new; required by the SDK to compile `.resx` files that contain binary data such as the form icon) |
| packages.config | yes | removed (migrated to `PackageReference`) |
| Project format | legacy non-SDK csproj | SDK-style csproj, `net481`, `UseWindowsForms` |

## Code changes required by CefSharp 158

1. `BrowserSettings.WebSecurity` no longer exists (Chromium removed the underlying
   setting). The application used it only to relax same-origin checks between the
   viewer page, book XHTML pages and `aeroepub://app/...` XHR endpoints. The
   `aeroepub` scheme is now registered as a **standard, secure, CORS-enabled and
   fetch-enabled** scheme (`CefCustomScheme.IsStandard/IsSecure/IsCorsEnabled/IsFetchEnabled`
   in `Program.ReadBook`), which gives every viewer/book/app URL the same origin
   `aeroepub://domain`. All such requests are same-origin now, so the old
   "disable web security" workaround is no longer needed.
2. `Cef.EnableHighDPISupport()` was removed from the API; DPI awareness is already
   declared in `app.manifest` (`<dpiAware>true</dpiAware>`), so the call was dropped.
3. `CefRuntime.SubscribeAnyCpuAssemblyResolver()` is called at startup so AnyCPU
   builds work (native binaries live in `x86\`/`x64\`/`arm64\` sub-folders). For
   x86/x64 builds it is a no-op because `CefSharp.Core.Runtime.dll` sits next to the
   exe and is found by default probing.
4. `app.manifest` now declares the Windows 10/11 `supportedOS` GUID, which
   CefSharp/Chromium 110+ require.
5. `ResourceHandler.FromString/FromByteArray/FromStream`, `ISchemeHandlerFactory.Create`,
   `ExecuteScriptAsync`, `EvaluateScriptAsync` and the rest of the APIs used by
   `AeroEpubSchemeHandlerFactory` (including the new `progress` endpoint and the
   ReadingState feature) are unchanged in 158 — the book loading pipeline itself
   needed no modification. The embedded resources are still compiled with
   the exact same names (`AeroEpubViewer.Res.*`).

## Build changes

* The csproj is SDK-style, so `dotnet build` works (also on machines without
  Visual Studio) and NuGet restore is automatic.
* `compile.bat` prefers the .NET SDK (`dotnet build`) and falls back to MSBuild
  via `vswhere`.
* Output layout is unchanged: `AeroEpubViewer\bin\x64\Release\AeroEpubViewer.exe`
  (natives next to the exe), so `package-release.ps1` keeps working as is.
* The GitHub Actions workflow (`.github/workflows/build.yml`) restores with
  `dotnet restore` instead of `nuget restore` (the NuGet CLI cannot restore
  SDK-style `PackageReference` projects); the build/pack steps are unchanged.
* `dotnet build` without a platform (AnyCPU) also works and produces an exe with
  natives in `x86\`/`x64\`/`arm64\` sub-folders.

### CI fix: NETSDK1047 "assets file doesn't have a target for 'net481/win-x64'"

On Windows the .NET SDK auto-infers a RuntimeIdentifier for .NET Framework exes
from the PlatformTarget (`Microsoft.NET.RuntimeIdentifierInference.targets`:
`PlatformTarget=x64` → `RuntimeIdentifier=win-x64`, `x86` → `win-x86`). The
inference only runs on Windows, so the same build passes on Linux but failed on
the Windows CI runner: restore ran without a platform (AnyCPU → no RID →
assets contained only the plain `net481` target), then MSBuild built with
`/p:Platform=x64`, inferred `RuntimeIdentifier=win-x64` and required a
`net481/win-x64` target in `project.assets.json` → `NETSDK1047`.

Fix in the csproj (works for every restore/build platform combination):

* `<RuntimeIdentifiers>win-x86;win-x64;win-arm64</RuntimeIdentifiers>` — restore
  now always generates assets for all RIDs the Windows inference can pick, so
  any platform-less restore followed by an x86/x64 build succeeds.
* `<AppendRuntimeIdentifierToOutputPath>false</AppendRuntimeIdentifierToOutputPath>`
  — pins the classic output layout (`bin\$(Platform)\$(Configuration)\`) even when
  someone builds explicitly with `-r win-x64`, which `package-release.ps1`,
  `compile.bat` and the CI packaging step depend on. (A RID from platform-target
  inference doesn't append to the path by default, but an explicit `-r` would.)

## Runtime requirements after the upgrade

* Windows 10 or newer (Chromium 158 does not support Windows 7/8/8.1).
* .NET Framework 4.8.1 (in-box on Windows 11; Windows 10 machines may need a
  one-time install from https://dotnet.microsoft.com/en-us/download/dotnet-framework/net481).
* Visual C++ 2022 Redistributable matching the build architecture
  (https://aka.ms/vs/17/release/vc_redist.x64.exe for x64).
