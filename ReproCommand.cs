using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.ExtensibleStorage;
using Autodesk.Revit.UI;
#if EVOLVE_10_4
using IntegrationApi = eVolve.Core.Revit.Integration.IntegrationAPI;
using SpoolingApi = eVolve.Core.Revit.Spooling.SpoolingAPI;
using ProductInfoApi = eVolve.Core.Revit.ProductInfo.ProductInfoAPI;
#else
using IntegrationApi = eVolve.Core.Revit.Integration.API;
using SpoolingApi = eVolve.Core.Revit.Spooling.API;
using ProductInfoApi = eVolve.Core.Revit.ProductInfo.API;
#endif

namespace EvolveVendorRepro;

/// <summary>
/// Calls read-only eVolve API methods on the active document and reports each result or exception.
/// Registered by EvolveVendorRepro.addin under a customer VendorId.
/// </summary>
[Transaction(TransactionMode.ReadOnly)]
public class ReproCommand : IExternalCommand
{
    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        var uiApp = commandData.Application;
        var doc = uiApp.ActiveUIDocument?.Document;
        var log = new StringBuilder();

        log.AppendLine($"Command:        {GetType().Name}");
        log.AppendLine($"ActiveAddInId:  {uiApp.ActiveAddInId?.GetGUID()}");
        log.AppendLine($"Revit:          {uiApp.Application.VersionName} {uiApp.Application.SubVersionNumber}");
        var evolveAsm = typeof(IntegrationApi).Assembly;
        log.AppendLine($"eVolve:         {evolveAsm.GetName().Version} ({evolveAsm.Location})");
        log.AppendLine($"eVolve ALC:     {AssemblyLoadContext.GetLoadContext(evolveAsm)?.Name}");
        log.AppendLine($"Document:       {doc?.Title ?? "(none)"}");
        log.AppendLine();

        log.AppendLine("-- eVolve API (no project storage) --");
        Probe(log, "ProductInfo.ProductName", () => ProductInfoApi.ProductName);
        Probe(log, "ProductInfo.ProductVersion", () => ProductInfoApi.ProductVersion);
        Probe(log, "ProductInfo.IsLicensed", () => ProductInfoApi.IsLicensed);

        if (doc is not null)
        {
            log.AppendLine();
            log.AppendLine("-- eVolve API (reads project storage) --");
            Probe(log, "Integration.GetProfileNames(Export)", () => string.Join(", ",
                IntegrationApi.GetProfileNames(doc, IntegrationApi.ProfileDirection.Export, IntegrationApi.IgnoreProfileNamesFeatureIdFilter, null)));
            Probe(log, "Integration.GetProfileNames(Import)", () => string.Join(", ",
                IntegrationApi.GetProfileNames(doc, IntegrationApi.ProfileDirection.Import, IntegrationApi.IgnoreProfileNamesFeatureIdFilter, null)));
            Probe(log, "Spooling.GetSpoolStatusParameterName", () => SpoolingApi.GetSpoolStatusParameterName(doc));
            Probe(log, "Spooling.GetSpoolStatusDefinitionNames", () => string.Join(", ", SpoolingApi.GetSpoolStatusDefinitionNames(doc)));
            Probe(log, "Spooling.SpoolNameExists(\"x\")", () => SpoolingApi.SpoolNameExists(doc, "x"));

            log.AppendLine();
            log.AppendLine("-- eVolve extensible-storage schemas (Revit API only) --");
            var schemas = Schema.ListSchemas()
                .Where(s => string.Equals(s.VendorId, "EVOLVE", StringComparison.OrdinalIgnoreCase))
                .OrderBy(s => s.SchemaName)
                .ToList();
            log.AppendLine($"{schemas.Count} schema(s) with VendorId EVOLVE in memory");
            foreach (var s in schemas)
            {
                log.AppendLine($"  {s.SchemaName,-40} read={s.ReadAccessLevel,-7} write={s.WriteAccessLevel,-7} " +
                               $"readGranted={s.ReadAccessGranted(),-5} writeGranted={s.WriteAccessGranted()}");
            }
        }

        var text = log.ToString();
        var path = Path.Combine(Path.GetTempPath(), $"evolve-vendor-repro-{GetType().Name}.txt");
        File.WriteAllText(path, text);
        new TaskDialog("eVolve vendor repro")
        {
            MainInstruction = GetType().Name,
            MainContent = $"Report written to {path}",
            ExpandedContent = text,
        }.Show();
        return Result.Succeeded;
    }

    private static void Probe(StringBuilder log, string name, Func<object?> call)
    {
        try
        {
            // Evaluate first: AppendLine($"...") writes the prefix before call() runs, so a throw left "OK" behind.
            var result = call();
            log.AppendLine($"OK    {name}: {result}");
        }
        catch (Exception ex)
        {
            var inner = ex is TargetInvocationException { InnerException: { } ie } ? ie : ex;
            log.AppendLine($"FAIL  {name}: {inner.GetType().Name}: {inner.Message}");
        }
    }
}

/// <summary>
/// Same probes, registered by EvolveVendorRepro.Control.addin under VendorId "eVolve" (as eVolve's own samples are).
/// Diagnostic only: shows the VendorId is the only difference.
/// </summary>
[Transaction(TransactionMode.ReadOnly)]
public class ControlCommand : ReproCommand;
