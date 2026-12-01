using MS3DPRINT.Manager.Core.Estimates;
using MS3DPRINT.Manager.Core.Filaments;
using MS3DPRINT.Manager.Desktop.Dashboard;
using MS3DPRINT.Manager.Desktop.Estimates;

namespace MS3DPRINT.Manager.Ui.Tests;

public sealed class EstimateFormTests
{
    private static readonly FilamentProfile Pla = new(Guid.NewGuid(), "Bambu", "Basic", "PLA", 20m, false, DateTimeOffset.Now, DateTimeOffset.Now);

    [Fact]
    public void A_new_print_estimate_gives_a_price()
    {
        var form = new EstimateForm { Filament = Pla };
        form.Reset(null, Pla);
        form.Weight = "50"; form.DurationHours = "1"; form.DurationMinutes = "30"; form.WriteDuration();

        var (inputs, result, error) = form.Calculate();

        Assert.Null(error);
        Assert.Equal("1,5", form.Hours);
        Assert.Equal(2, inputs!.EngineVersion);
        Assert.True(result!.FinalPrice > 0);
    }

    [Theory]
    [InlineData("1", "60", "Corrigez la durée : heures entières et minutes inférieures à 60.")]
    [InlineData("1,5", "0", "Corrigez la durée : heures entières et minutes inférieures à 60.")]
    public void A_wrong_duration_is_refused(string hours, string minutes, string message)
    {
        var form = new EstimateForm { Filament = Pla };
        form.DurationHours = hours; form.DurationMinutes = minutes; form.WriteDuration();

        Assert.Equal(message, form.Calculate().Error);
    }

    [Fact]
    public void Printing_without_filament_is_refused_but_modelling_is_not()
    {
        var form = new EstimateForm();
        Assert.Equal("Choisissez un filament, ou ajoutez-en un avec « Nouveau filament ».", form.Calculate().Error);

        form.Scope = 1; form.Design = "80";
        Assert.Null(form.Calculate().Error);
    }

    [Fact]
    public void Quantity_must_be_a_whole_number()
    {
        var form = new EstimateForm { Filament = Pla, Quantity = "2,5" };
        Assert.Equal("La quantité de pièces doit être un nombre entier d’au moins 1.", form.Calculate().Error);
    }

    [Fact]
    public void A_draft_comes_back_as_typed()
    {
        var form = new EstimateForm { Filament = Pla, Name = "Pots", Weight = "12,5", Discount = "abc" };
        form.Costs.Add(new CostRow { Name = "Scan", Amount = "40", RepeatOnFailure = true });

        var copy = new EstimateForm();
        copy.RestoreDraft(form.ToDraft(Guid.NewGuid(), null, null), [], true);

        Assert.Equal("Pots", copy.Name);
        Assert.Equal("12,5", copy.Weight);
        Assert.Equal("abc", copy.Discount);
        Assert.Equal("Scan", Assert.Single(copy.Costs).Name);
    }

    /// <summary>
    /// Parity with the current version on a real workspace: every saved estimate reopened and recalculated gives its saved
    /// price. Runs only when MS3DPRINT_ESTIMATE_PARITY names a workspace (a copy, never written).
    /// </summary>
    [Fact]
    public void Saved_estimates_recalculate_to_their_saved_price()
    {
        if (Environment.GetEnvironmentVariable("MS3DPRINT_ESTIMATE_PARITY") is not { Length: > 0 } root) return;
        var inventory = new WorkspaceInventoryReader();
        var filaments = inventory.LoadFilaments(root); var printers = inventory.LoadPrinters(root);
        var projects = new WorkspaceProjectReader().Load(root);
        var differences = new List<string>();
        var checkedCount = 0;
        // V2 estimates keep every price they used; historic ones recompute the material with today's filament price.
        foreach (var estimate in new EstimateStore(root).LoadReadable().Where(e => e.Inputs.EngineVersion == 2))
        {
            var form = new EstimateForm
            {
                FleetHourlyRate = MS3DPRINT.Manager.Core.Printers.PrinterCostCalculator.FleetHourlyRate(printers),
                FleetMaintenance = MS3DPRINT.Manager.Core.Printers.PrinterCostCalculator.FleetMaintenanceHourlyRate(printers),
                FleetPowerWatts = MS3DPRINT.Manager.Core.Printers.PrinterCostCalculator.FleetAveragePowerWatts(printers)
            };
            form.Load(estimate, filaments, projects, printers);
            var (_, result, error) = form.Calculate();
            checkedCount++;
            if (error is not null) differences.Add($"{estimate.Name}: {error}");
            else if (result!.FinalPrice != estimate.Result.FinalPrice) differences.Add($"{estimate.Name}: {estimate.Result.FinalPrice} → {result.FinalPrice}");
        }
        Assert.True(checkedCount > 0, "Aucun devis V2 dans cet atelier.");
        Assert.True(differences.Count == 0, $"{differences.Count} / {checkedCount} : " + string.Join(" | ", differences));
    }

    [Fact]
    public void A_slicer_file_with_several_plates_switches_to_per_plate_data()
    {
        var form = new EstimateForm { Filament = Pla };
        form.Reset(null, Pla);

        var message = form.ApplySlicer(new SlicerEstimate(123.5m, 185, 2), "plateaux.gcode.3mf");

        Assert.Equal("123,5", form.Weight);
        Assert.Equal(("3", "5"), (form.DurationHours, form.DurationMinutes));
        Assert.Equal(1, form.DataMode);
        Assert.True(form.PrintDataEntered);
        Assert.Equal("« plateaux.gcode.3mf » : 123,5 g et 3 h 05 min pour 2 plateaux.", message);
    }

    [Fact]
    public void A_single_slicer_plate_asks_to_check_piece_or_plate()
    {
        var form = new EstimateForm { Filament = Pla };
        form.Reset(null, Pla);

        var message = form.ApplySlicer(new SlicerEstimate(40m, 60, 1) { FromLength = true }, "piece.gcode");

        Assert.Equal(0, form.DataMode);
        Assert.Contains("PLA 1,75 mm", message);
        Assert.EndsWith("Vérifiez s’il s’agit d’une pièce ou d’un plateau.", message);
        Assert.StartsWith("« projet.3mf » ne contient pas encore de tranchage", EstimateForm.SlicerMissing("projet.3mf"));
    }
}
