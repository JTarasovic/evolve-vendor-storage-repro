# eVolve API: customer add-ins can't read eVolve's project storage

A minimal Revit add-in showing that calls to the eVolve Electrical **Integration** and **Spooling** APIs fail from a customer's own add-in with:

```
Autodesk.Revit.Exceptions.ArgumentException: Reading of Entities of this Schema is not allowed to the current add-in.
Parameter name: schema
```

eVolve's extensible-storage schemas (`ExternalIntegrationConfiguration`, `SpoolingConfiguration`, `ProjectGlobalConfiguration`, …) are created with read and write access set to `Vendor` and vendor id `EVOLVE`. Revit only lets an add-in whose manifest declares `<VendorId>eVolve</VendorId>` read them. The API methods read that storage in the calling add-in's context, so they fail for any other add-in.

## What it does

One read-only external command, registered under two manifests that differ only in `VendorId`:

| Command | Manifest `VendorId` |
|---|---|
| **eVolve repro (customer VendorId)** | `Customer` |
| **eVolve repro (control, VendorId eVolve)** | `eVolve`, as eVolve's public samples declare. A diagnostic control only, to show the VendorId is the only difference. |

Each run calls on the active document:

1. `ProductInfo` `ProductName`, `ProductVersion`, `IsLicensed`: no project storage.
2. `Integration.GetProfileNames` (Export and Import), `Spooling.GetSpoolStatusParameterName`, `Spooling.GetSpoolStatusDefinitionNames`, `Spooling.SpoolNameExists`: these read project storage.
3. Revit's own `Schema.ReadAccessGranted()` / `WriteAccessGranted()` for every schema with vendor id `EVOLVE`. This step doesn't touch eVolve's code at all.

The report goes to a task dialog and to `%TEMP%\evolve-vendor-repro-<Command>.txt`. Revit may put `%TEMP%` in a per-session subfolder, so the dialog shows the full path.

## Results (Revit 2025.5, eVolve Electrical 10.2.1.8276, project from eVolve's `eE_Project_Template.rte`)

| Call | `VendorId=Customer` | `VendorId=eVolve` (control) |
|---|---|---|
| ProductInfo (name, version, licensed) | OK | OK |
| `Integration.GetProfileNames(Export)` | ArgumentException (above) | OK, 29 profiles |
| `Integration.GetProfileNames(Import)` | ArgumentException | OK |
| `Spooling.GetSpoolStatusParameterName` | ArgumentException | OK |
| `Spooling.GetSpoolStatusDefinitionNames` | ArgumentException | OK |
| `Spooling.SpoolNameExists("x")` | False | False |
| `ReadAccessGranted` / `WriteAccessGranted`, all 25 `EVOLVE` schemas | False / False | True / True |

In a fresh Revit 2026.5 session (same eVolve version), the two `GetProfileNames` calls failed the same way, but the two spool-status reads succeeded, so whether those fail seems to depend on session state. `Spooling.CreateSpool` has also failed from a customer add-in with "Revit is preventing the spool from being created.: Reading of Entities of this Schema is not allowed to the current add-in."

## Build and run

Requirements: Windows, Revit 2025 or 2026 with eVolve Electrical installed, and the .NET SDK (10 for Revit 2025.5 / 2026.5, whose API assemblies target .NET 10).

```powershell
# Build and register for one Revit version (per user, %APPDATA%\Autodesk\Revit\Addins\<year>)
.\install.ps1 -RevitVersion 2026            # customer VendorId only
.\install.ps1 -RevitVersion 2026 -Control   # also the VendorId=eVolve control
.\install.ps1 -RevitVersion 2026 -Uninstall
```

Then start Revit, open a project that has eVolve configuration (for example one made from `eE_Project_Template.rte`), allow the unsigned add-in to load, and run the commands from **Add-Ins → External Tools**.

Build only:

```powershell
dotnet build -p:RevitVersion=2026
# Non-default install folders:
dotnet build -p:RevitDir="D:\Revit 2026" -p:EvolveDir="D:\eVolve\eVolve Electrical for Revit 2026"
# Earlier Revit updates on .NET 8:
dotnet build -p:RevitVersion=2025 -p:TargetFramework=net8.0-windows
```

References to `RevitAPI.dll`, `RevitAPIUI.dll` and `eVolveElectrical.dll` come from the install folders and aren't copied to the output. eVolve 10.4 renamed the API classes (`API` → `IntegrationAPI`, `SpoolingAPI`, `ProductInfoAPI`) and added `Evolve.dll`. The project detects 10.4+ from `Evolve.dll` and compiles against either.

## The question

eVolve's Data Interchange API documentation describes the API as open to all customers. Are customer add-ins meant to be able to call the Integration and Spooling APIs, and if so, how? For example: public read access on the configuration schemas, an API path that reads storage in eVolve's own add-in context, or a supported way to register.
