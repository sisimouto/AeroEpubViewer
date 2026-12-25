# Upgrade notes: .NET Framework 4.8.1 + CefSharp 158 → .NET 11 + CefSharp 158

This round moved the app from .NET Framework 4.8.1 to modern **.NET 11**
(`net11.0-windows`, the current stable .NET release) and refreshed every
NuGet dependency to its latest version. The way book content loads (custom
`aeroepub://` scheme) is unchanged. Applied on top of branch
`sisimouto-patch-2` (the .NET Framework 4.8.1 + CefSharp 158 state).

## Summary of changes

| Item | Before | After |
| ---- | ------ | ----- |
| Target framework | `net481` (.NET Framework 4.8.1 — frozen, final version of .NET Framework) | `net11.0-windows` (.NET 11, current stable) |
| CefSharp package | `CefSharp.WinForms` 158.0.70 (only ships .NET Framework 4.6.2 assets) | `CefSharp.WinForms.NETCore` 158.0.70 (same version/API, Chromium 158; ships `net6.0-windows7.0` assets, pulls `CefSharp.Common.NETCore`) |
| SharpCompress | 1.0.0 | 1.0.0 (unchanged — latest release; the upstream project is archived) |
| System.Resources.Extensions | 10.0.16 | dropped — the Windows Desktop framework provides it on `net11.0-windows` (referencing the NuGet package triggers NU1510) |
| System.Configuration.ConfigurationManager | — | dropped — same reason: `Properties/Settings.Designer.cs`'s `ApplicationSettingsBase` comes from the Windows Desktop framework, so no package is needed |
| classic `<Reference>` list (System, System.Core, System.Web, System.Windows.Forms, PresentationCore, WindowsBase, …) | explicit references | removed — WinForms/WPF come from `UseWindowsForms`/`UseWPF`, the rest are in-box |
| `App.config` (`supportedRuntime`) | present | removed (not used by modern .NET) |
| stale `packages.config` (leftover listing CefSharp 86) | present | removed (project was already `PackageReference`) |
| binding redirect properties (`AutoGenerateBindingRedirects`, …) | present | removed (not applicable on modern .NET) |
| `AeroEpubViewer.sln` | Any CPU + x64 only | Any CPU + x64 + x86 (matches `<Platforms>` in the csproj) |

CefSharp stays at **158.0.70 / Chromium 158**, which is the latest CefSharp
release on both package families (checked 2026-12-24: 158.0.70 is the newest
version on NuGet for `CefSharp.WinForms`, `CefSharp.WinForms.NETCore`,
`CefSharp.Common` and `CefSharp.Common.NETCore`). Since 2025 the plain
`CefSharp.*` packages are ".NET Framework only" — their nuspec/README is
literally titled "CefSharp for .NET Framework" and they contain just
`lib/net462` assets. Modern .NET must use the `*.NETCore` package family.

## Code changes required by modern .NET

1. **`System.Web.Script.Serialization.JavaScriptSerializer` does not exist.**
   Added `Utils/JsonUtil.cs`, a small System.Text.Json-based replacement whose
   `DeserializeObject` returns the exact same object shapes JavaScriptSerializer
   produced (`Dictionary<string, object>` / `object[]` / `string` / `bool` /
   numbers), so the parsing code in `TranslateService.cs` and `DictService.cs`
   kept working with only the serializer call sites swapped.
2. **`Thread.Abort()` throws `PlatformNotSupportedException`.**
   `SearchService` now uses a cooperative `volatile bool cancelRequested` flag:
   the search worker checks it in `WorkCheck()` (and inside the pause spin loop)
   and exits with `OperationCanceledException`; `Stop()`/`Start()` request cancel
   and join the old worker briefly before starting a new search.
3. **`CefRuntime.SubscribeAnyCpuAssemblyResolver()` does not exist in the
   .NETCore package family.** AnyCPU is instead handled by the standard NuGet
   `runtimes/<rid>/lib` layout plus `Ijwhost.dll` that the `*.NETCore` packages
   ship — nothing to call at startup, so the call was dropped from `Program.Main`.
4. **Code pages are no longer registered by default.** Modern .NET only knows
   UTF-8/ASCII/Latin1 out of the box; ZIP entries with non-UTF-8 (Japanese/
   Chinese) file names in EPUBs would be mis-decoded. `Program.Main` now calls
   `Encoding.RegisterProvider(CodePagesEncodingProvider.Instance)` once at
   startup (`ImageArchive` already did this on its own path).
5. **DPI awareness** moved from `app.manifest` (`<dpiAware>true</dpiAware>`) to
   `Application.SetHighDpiMode(HighDpiMode.SystemAware)` in `Program.Main`
   (same System-Aware behavior, removes WinForms analyzer warning WFO0003).
6. **`Properties/AssemblyInfo.cs`** now declares
   `[assembly: TargetPlatform("Windows7.0")]` and
   `[assembly: SupportedOSPlatform("Windows7.0")]` manually. The project keeps
   `GenerateAssemblyInfo=false` (own AssemblyInfo.cs), but with it the SDK no
   longer generates these attributes, which produced ~200 false CA1416
   "only supported on windows" warnings for every WinForms/GDI+ call site.
7. `HttpUtility.ParseQueryString` (`AeroEpubSchemeHandlerFactory`) is in-box on
   modern .NET — unchanged. `ImageHack`'s WPF `BitmapDecoder`/`BmpBitmapEncoder`
   is why the csproj now sets `UseWPF=true` in addition to `UseWindowsForms`.
8. `System.Speech`, `System.Deployment`, `Microsoft.CSharp` and the rest of the
   old reference list were verified unused and simply dropped.

## Runtime fix: "Could not load ... CefSharp.Core.Runtime.dll"

The first net11.0 build compiled cleanly but failed at startup with
`System.IO.FileNotFoundException: Could not load file or assembly
'...\runtimes\win-x64\lib\net6.0\CefSharp.Core.Runtime.dll'. The specified module
could not be found.` Root cause (verified against the package contents):

* `CefSharp.Core.Runtime.dll` is a mixed-mode (C++/CLI) assembly that
  **statically imports** `libcef.dll` (PE import table also lists `Ijwhost.dll`,
  `MSVCP140.dll`, `VCRUNTIME140*.dll`).
* The CEF runtime packages ship their natives only through the NuGet RID graph
  (`chromiumembeddedframework.runtime` maps RIDs to the per-architecture
  `chromiumembeddedframework.runtime.win-*` packages via its `runtime.json`).
  Without a `RuntimeIdentifier` that graph never materializes, so a platform-less
  (AnyCPU/portable) build **copies no `libcef.dll` at all** — and even where files
  exist, the OS loader (unlike the .NET host) never searches `runtimes\<rid>\`
  folders; it only checks the DLL's own directory, the app directory, system
  directories and `PATH`.

Fix (three parts, all in this repo):

1. `Platform=x64`/`x86` builds set `RuntimeIdentifier=win-x64`/`win-x86`, so
   NuGet copies the whole CEF runtime **next to the exe** — the classic flat
   layout; all static imports resolve.
2. The per-architecture `chromiumembeddedframework.runtime.win-*` packages are
   referenced explicitly so the portable AnyCPU build also copies the natives
   into `runtimes\<rid>\native\` (keep the version in sync with CefSharp's CEF
   version).
3. `Program.EnablePortableCefRuntimeResolution()` prepends
   `runtimes\<rid>\native\` to `PATH` before CefSharp initializes (the OS loader
   searches PATH last, and the variable is inherited by the
   `CefSharp.BrowserSubprocess.exe` child process). It is a no-op for the flat
   RID-specific layouts, which simply have no `runtimes\` folder.

Note for deployment: this error can also appear on machines without the
Visual C++ 2022 Redistributable (`VCRUNTIME140.dll` etc. are static imports of
`CefSharp.Core.Runtime.dll` as well) — installing
https://aka.ms/vs/17/release/vc_redist.x64.exe is a documented requirement.

## Build changes

* `TargetFramework=net11.0-windows`, `UseWindowsForms` + `UseWPF`; output layout
  is unchanged (`bin\<Platform>\<Configuration>\AeroEpubViewer.exe` with all CEF
  binaries next to the exe — see the Runtime fix below).
* `Platform=x64`/`x86` builds now set `RuntimeIdentifier` (`win-x64`/`win-x86`)
  in the csproj, so NuGet copies the CEF runtime (`libcef.dll`, `chrome_elf.dll`,
  `icudtl.dat`, `vk_swiftshader.dll`, `locales\`, `CefSharp.BrowserSubprocess.*`,
  `Ijwhost.dll`, …) **next to the exe**, exactly like the old .NET Framework
  packages did. `AppendRuntimeIdentifierToOutputPath=false` keeps the classic
  `bin\<Platform>\<Configuration>\` output path.
* The three `chromiumembeddedframework.runtime.win-{x86,x64,arm64}` packages are
  referenced explicitly (the `RuntimeIdentifiers` list remains for the
  platform-less restore → RID build flow / NETSDK1047). In portable (AnyCPU)
  builds `NoWarn NU1504` silences the duplicate-reference warning raised because
  CefSharp's own build targets add the same references.
* Requires the **.NET SDK 11** to build (`compile.bat` already preferred
  `dotnet build`). `package-release.ps1` now also prefers `dotnet build` and only
  falls back to VS MSBuild, since VS 2022's MSBuild cannot build `net11.0-*`
  projects; the GitHub `windows-2025` runner image ships .NET SDK 11.0.101, so
  `.github/workflows/build.yml` needed no changes.
* The solution now also offers Debug/Release|x86 (previously only Any CPU/x64,
  while the csproj already advertised x86 — a `Release|x86` solution build
  failed with MSB4126).
* Building on non-Windows works with `-p:EnableWindowsTargeting=true` (that is
  how this migration was compile-verified on Linux; the produced apphost binary
  name only carries the `.exe` extension when built on Windows).

## Runtime requirements after the upgrade

* Windows 10 or newer (Chromium 158 does not support Windows 7/8/8.1).
* [.NET 11 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/11.0)
  matching the build architecture (x64 by default). This replaces the old
  ".NET Framework 4.8.1" requirement — .NET Framework is frozen at 4.8.1 and
  will not see new versions, which is why the app moved to modern .NET.
* Visual C++ 2022 Redistributable matching the build architecture
  (https://aka.ms/vs/17/release/vc_redist.x64.exe for x64).
* `Kfx2Epub`'s kfx2epub tool is unaffected (it is a separate framework-dependent
  executable that only needs its own .NET Desktop Runtime 8+).

---

# Previous upgrade (kept for reference): .NET Framework 4.7.2 + CefSharp 86 → .NET Framework 4.8.1 + CefSharp 158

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
   *(Superseded in the .NET 11 round: DPI awareness now comes from
   `Application.SetHighDpiMode` instead of the manifest.)*
3. `CefRuntime.SubscribeAnyCpuAssemblyResolver()` is called at startup so AnyCPU
   builds work (native binaries live in `x86\`/`x64\`/`arm64\` sub-folders). For
   x86/x64 builds it is a no-op because `CefSharp.Core.Runtime.dll` sits next to the
   exe and is found by default probing. *(Superseded in the .NET 11 round: not
   needed with the `*.NETCore` package family.)*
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
