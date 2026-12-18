using System.Globalization;
using MS3DPRINT.Manager.Core.Estimates;
using MS3DPRINT.Manager.Core.Filaments;
using MS3DPRINT.Manager.Core.Printers;
using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Desktop.Dashboard;

namespace MS3DPRINT.Manager.Desktop.Estimates;

/// <summary>A machine of the « Répartition sur plusieurs machines » section, as typed.</summary>
public sealed class MachineRow
{
    public string Name { get; set; } = "";
    public string Hours { get; set; } = "0";
    public string Rate { get; set; } = "0";
    public string Maintenance { get; set; } = "0";
    public string Power { get; set; } = "";
    public Guid? PrinterId { get; set; }
}

/// <summary>An extra service (scan, preparation, control…), as typed.</summary>
public sealed class CostRow
{
    public string Name { get; set; } = "Prestation";
    public string Amount { get; set; } = "0";
    public bool RepeatOnFailure { get; set; }
    public bool Enabled { get; set; } = true;
}

/// <summary>
/// The estimate form as typed (MainWindow.Estimates*.cs moved off the interface): the text of every field, the choices, the
/// machine and cost rows; it builds the same <see cref="EstimateInputs"/> as the current version, so a price is identical in
/// both. Field names follow the draft keys of EstimateDraft.
/// </summary>
public sealed class EstimateForm
{
    public static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");
    public const string DefaultName = "Nouvelle estimation";

    // ───── Text of the fields ─────
    public string Name { get; set; } = DefaultName;
    public string Quantity { get; set; } = "1";
    public string Weight { get; set; } = "100";
    public string Hours { get; set; } = "2";
    public string DurationHours { get; set; } = "2";
    public string DurationMinutes { get; set; } = "0";
    public string Rate { get; set; } = "2";
    public string Kwh { get; set; } = "0,25";
    public string Electricity { get; set; } = "0";
    public string Design { get; set; } = "0";
    public string Labor { get; set; } = "0";
    public string PostProcessing { get; set; } = "0";
    public string Consumables { get; set; } = "0";
    public string Packaging { get; set; } = "0";
    public string Misc { get; set; } = "0";
    public string Margin { get; set; } = "30";
    public string Failure { get; set; } = "5";
    public string Discount { get; set; } = "0";
    /// <summary>Frais de port billed to the client at the carrier’s price (engine 2 only).</summary>
    public string Shipping { get; set; } = "0";
    public string Fee { get; set; } = "5";
    public string Capacity { get; set; } = "0";
    public string ExtraGrams { get; set; } = "0";
    public string MaterialPrice { get; set; } = "0";
    public string Maintenance { get; set; } = "0";
    public string Power { get; set; } = "";
    public string SalesShare { get; set; } = "100";
    public string BicShare { get; set; } = "0";
    public string Commercial { get; set; } = "";
    public string Supplier { get; set; } = "";
    public string Purchase { get; set; } = "";
    public string Transport { get; set; } = "0";

    // ───── Choices ─────
    public int EngineVersion { get; set; } = 2;
    public bool IsV2 => EngineVersion == 2;
    /// <summary>0 = impression, 1 = modélisation seule, 2 = impression + modélisation.</summary>
    public int Scope { get; set; }
    /// <summary>0 = poids et durée pour une pièce, 1 = pour un plateau ou toute la commande.</summary>
    public int DataMode { get; set; }
    public FilamentProfile? Filament { get; set; }
    /// <summary>The printer of the estimate; null = weighted average of the fleet.</summary>
    public PrinterProfile? Printer { get; set; }
    public ProjectSummary? Project { get; set; }
    public bool WeightIncludesSupports { get; set; } = true;
    public bool Outsourced { get; set; }
    /// <summary>0 ventes, 1 BIC, 2 BNC, 3 réparti.</summary>
    public int ChargeCategory { get; set; }
    public List<MachineRow> Machines { get; } = [];
    public List<CostRow> Costs { get; } = [];
    public EstimateCharges QuoteCharges { get; set; } = new();
    public EstimatePricingMode PricingMode { get; set; } = EstimatePricingMode.TargetMargin;
    public PieceFeeKind FeeKind { get; set; } = PieceFeeKind.CommercialSupplement;
    public decimal GeneralFixedCost { get; set; }
    public string? ChargePresetId { get; set; }
    public IReadOnlyList<QuantityPriceTier>? QuantityTiers { get; set; }
    public CostFrequency[] Frequencies { get; set; } = [CostFrequency.PerOrder, CostFrequency.PerAttempt, CostFrequency.PerGoodPiece, CostFrequency.PerAttempt, CostFrequency.PerOrder, CostFrequency.PerOrder];

    // ───── State ─────
    /// <summary>The saved estimate being edited (or the source of a duplicate).</summary>
    public EstimateProfile? Loaded { get; set; }
    public bool IsDuplicate { get; set; }
    /// <summary>The user typed the slicer's weight and time (or dropped its file): 100 g and 2 h are only examples.</summary>
    public bool PrintDataEntered { get; set; }
    public bool DurationInvalid { get; private set; }

    // ───── Fleet (from the printers of the workshop) ─────
    public decimal FleetHourlyRate { get; set; }
    public decimal FleetMaintenance { get; set; }
    public int? FleetPowerWatts { get; set; }

    public bool IsModellingOnly => Scope == 1;
    public bool IsOutsourced => IsV2 && Scope != 1 && Outsourced;
    public bool InternalPrinting => !IsModellingOnly && !IsOutsourced;
    public bool ReferenceRateUsed => !IsV2 || Machines.Count == 0;

    public static string Exact(decimal value) => value.ToString("0.############################", French);

    public static bool TryValue(string? value, out decimal result) =>
        decimal.TryParse(value?.Replace(',', '.'), NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite,
            CultureInfo.InvariantCulture, out result);

    private static decimal Number(string? text)
    {
        if (!TryValue(text, out var value) || value < 0) throw new ArgumentException("Saisissez des montants, poids, durées et taux positifs avec une virgule ou un point.");
        return value;
    }

    private static int? PowerOf(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        if (!int.TryParse(text, out var power) || power < 0) throw new ArgumentException("La puissance doit être un nombre entier positif de watts, ou vide.");
        return power;
    }

    // ───── Duration: hours and minutes ↔ decimal hours ─────

    public void ReadDuration()
    {
        if (!TryValue(Hours, out var total) || total < 0) return;
        DurationHours = Exact(decimal.Truncate(total));
        DurationMinutes = Exact((total - decimal.Truncate(total)) * 60);
        DurationInvalid = false;
    }

    public void WriteDuration()
    {
        DurationInvalid = !TryValue(DurationHours, out var hours) || hours < 0 || hours != decimal.Truncate(hours)
            || !TryValue(DurationMinutes, out var minutes) || minutes < 0 || minutes >= 60;
        if (DurationInvalid) { Hours = "—"; return; }
        TryValue(DurationMinutes, out var validMinutes);
        try { Hours = Exact(hours + validMinutes / 60m); }
        catch (OverflowException) { DurationInvalid = true; Hours = "—"; }
    }

    /// <summary>Weight and time read from the slicer's file (ApplySlicerFileAsync); the message to show.</summary>
    public string ApplySlicer(SlicerEstimate estimate, string fileName)
    {
        Weight = Exact(estimate.Grams);
        DurationHours = (estimate.Minutes / 60).ToString();
        DurationMinutes = (estimate.Minutes % 60).ToString();
        WriteDuration();
        PrintDataEntered = true;
        // A file holds a whole plate (or several): a single sliced piece is the only case where "per piece" stays right.
        if (estimate.Plates > 1 && DataMode != 1) DataMode = 1;
        var plates = estimate.Plates > 1 ? $" pour {estimate.Plates} plateaux" : "";
        return $"« {fileName} » : {Exact(estimate.Grams)} g et {estimate.Minutes / 60} h {estimate.Minutes % 60:00} min{plates}."
            + (estimate.FromLength ? " Poids calculé pour du PLA 1,75 mm : corrigez-le pour une autre matière." : "")
            + (DataMode != 1 ? " Vérifiez s’il s’agit d’une pièce ou d’un plateau." : "");
    }

    /// <summary>Why a slicer file gave nothing.</summary>
    public static string SlicerMissing(string fileName) => fileName.EndsWith(".3mf", StringComparison.OrdinalIgnoreCase)
        ? $"« {fileName} » ne contient pas encore de tranchage : tranchez le plateau dans le slicer, enregistrez, puis recommencez."
        : $"« {fileName} » : poids et durée introuvables dans ce fichier.";

    // ───── Printer, electricity, charges ─────

    /// <summary>Takes the rate, maintenance and power of the chosen printer (or the fleet).</summary>
    public void ApplyPrinter()
    {
        // A rate read from the printer sheet is shown to the ten-thousandth of a euro, not 28 decimals (0,2727… €/h).
        Rate = Exact(Math.Round(Printer is null ? FleetHourlyRate : PrinterCostCalculator.HourlyRate(Printer), 4));
        Maintenance = Exact(Printer?.MaintenanceHourlyRate ?? FleetMaintenance);
        Power = (Printer is null ? FleetPowerWatts : Printer.PowerWatts)?.ToString() ?? "";
    }

    /// <summary>The electricity is computed from time, power and kWh price when the power is known (one machine).</summary>
    public bool ElectricityAutomatic => !(IsV2 && Machines.Count > 0) && EffectivePower is > 0;

    private int? EffectivePower => IsV2 ? (string.IsNullOrWhiteSpace(Power) ? null : int.TryParse(Power, out var p) && p >= 0 ? p : null) : FleetPowerWatts;

    public string ElectricityLabel => IsV2 && Machines.Count > 0 ? "Électricité manuelle des machines sans puissance (par passage ; 0 si toutes connues)"
        : ElectricityAutomatic ? "Électricité par pièce / ensemble (calcul automatique)" : "Électricité par pièce / ensemble (puissance non renseignée)";

    public void RecalculateElectricity()
    {
        if (!ElectricityAutomatic || !TryValue(Hours, out var hours) || !TryValue(Kwh, out var price) || hours < 0 || price < 0) return;
        Electricity = Exact(hours * EffectivePower!.Value / 1000m * price);
    }

    public void SetCharges(EstimateCharges charges)
    {
        QuoteCharges = charges;
        SalesShare = Exact(charges.SalesSharePercent); BicShare = Exact(charges.ServicesBicSharePercent);
        ChargeCategory = charges.SalesSharePercent == 100 ? 0 : charges.ServicesBicSharePercent == 100 ? 1
            : charges.SalesSharePercent == 0 && charges.ServicesBicSharePercent == 0 ? 2 : 3;
    }

    public EstimateCharges ReadCharges() => QuoteCharges with { SalesSharePercent = Number(SalesShare), ServicesBicSharePercent = Number(BicShare) };

    public void ChooseChargeCategory(int category)
    {
        ChargeCategory = category;
        switch (category)
        {
            case 0: SalesShare = "100"; BicShare = "0"; break;
            case 1: SalesShare = "0"; BicShare = "100"; break;
            case 2: SalesShare = "0"; BicShare = "0"; break;
        }
    }

    /// <summary>The charges line under the category (UpdateEstimateWorkshopSummary).</summary>
    public string ChargeSummary
    {
        get
        {
            try
            {
                var c = ReadCharges(); var rate = EstimateCalculatorV2.ChargeRatePercent(c);
                var social = EstimateCalculatorV2.ChargeRatePercent(c with { ContributionsEnabled = false, CommercialEnabled = false });
                return $"Charges retenues : {rate:0.###} % du prix final.\nCotisations : {social:0.###} % · Contributions : {(c.ContributionsEnabled ? c.ContributionPercent : 0):0.###} % · Commissions : {(c.CommercialEnabled ? c.CommercialPercent : 0):0.###} %."
                    + (rate == 0 ? " Configurez les cotisations de votre atelier si elles s’appliquent." : "");
            }
            catch (ArgumentException) { return "Vérifiez les parts de ventes et de prestations : leur somme ne doit pas dépasser 100 %."; }
        }
    }

    public string WorkshopSummary => $"{(PricingMode == EstimatePricingMode.TargetMargin ? "Marge cible" : "Majoration")} : {Margin} % · Aléas : {Failure} %\nForfait : {Fee} €/pièce · Électricité : {Kwh} €/kWh";

    // ───── Restoring a saved estimate, the workshop defaults, a new estimate ─────

    /// <summary>The V2 part of saved inputs (RestoreEstimateV2): costs come back as totals of the order.</summary>
    public void RestoreV2(EstimateInputs inputs)
    {
        QuantityTiers = inputs.V2?.QuantityTiers?.ToArray();
        var options = inputs.V2 ?? new(); var p = options.Production; var c = options.Charges ?? new();
        EngineVersion = inputs.EngineVersion == 2 ? 2 : 1;
        Supplier = options.Subcontracting?.Supplier ?? "";
        Purchase = options.Subcontracting is null ? "" : Exact(options.Subcontracting.PurchaseCost);
        Transport = Exact(options.Subcontracting?.ShippingCost ?? 0);
        Outsourced = options.Subcontracting is not null;
        PricingMode = options.PricingMode; FeeKind = options.FeeKind;
        Capacity = (p?.PiecesPerPlate ?? 0).ToString(); ExtraGrams = Exact(p?.ExtraWeightGrams ?? 0);
        MaterialPrice = Exact(p?.MaterialPricePerKg ?? Filament?.PricePerKg ?? 0);
        WeightIncludesSupports = p?.WeightIncludesSupports ?? true;
        Maintenance = Exact(p?.MaintenanceHourlyRate ?? 0); Power = p?.PowerWatts?.ToString() ?? "";
        if (p?.PrinterId is { } id && Printer?.Id != id)
            // A printer no longer in the list is kept as a snapshot of the saved rates.
            Printer = new PrinterProfile(id, "", "", p.PrinterName ?? "Machine enregistrée", p.MachineHourlyRate, "", false, DateTimeOffset.MinValue, DateTimeOffset.MinValue,
                PowerWatts: p.PowerWatts, UseManualHourlyRate: true, MaintenanceHourlyRate: p.MaintenanceHourlyRate);
        else if (p?.PrinterId is null) Printer = null;
        SetCharges(c);
        GeneralFixedCost = options.GeneralFixedCost;
        ChargePresetId = options.ChargePresetId;
        Commercial = options.CommercialPrice is { } price ? Exact(price) : "";
        Shipping = Exact(options.ShippingBilled);
        Frequencies = [options.DesignFrequency, options.LaborFrequency, options.PostProcessingFrequency, options.ConsumablesFrequency, options.PackagingFrequency, options.MiscFrequency];
        var runs = EstimateCalculatorV2.ProductionRuns(inputs.Quantity, inputs.PrintDataForWholeOrder, p?.PiecesPerPlate ?? 0);
        decimal Total(decimal amount, CostFrequency frequency) => inputs.EngineVersion != 2 || options.ComplementaryCostsAreTotals ? amount
            : amount * (frequency == CostFrequency.PerAttempt ? runs : frequency == CostFrequency.PerGoodPiece ? inputs.Quantity : 1);
        Design = Exact(Total(inputs.DesignCost, Frequencies[0])); Labor = Exact(Total(inputs.LaborCost, Frequencies[1]));
        PostProcessing = Exact(Total(inputs.PostProcessingCost, Frequencies[2])); Consumables = Exact(Total(inputs.ConsumablesCost, Frequencies[3]));
        Packaging = Exact(Total(inputs.PackagingShippingCost, Frequencies[4])); Misc = Exact(Total(inputs.MiscCost, Frequencies[5]));
        Machines.Clear();
        foreach (var a in p?.Allocations ?? [])
            Machines.Add(new MachineRow { Name = a.Name, Hours = Exact(a.Hours), Rate = Exact(a.HourlyRate), Maintenance = Exact(a.MaintenanceHourlyRate), Power = a.PowerWatts?.ToString() ?? "", PrinterId = a.PrinterId });
        Costs.Clear();
        foreach (var item in options.ExtraCosts ?? [])
            Costs.Add(new CostRow { Name = item.Name, Amount = Exact(Total(item.Amount, item.Frequency)), RepeatOnFailure = item.Frequency == CostFrequency.PerAttempt, Enabled = item.Enabled });
    }

    /// <summary>The workshop settings (ApplyWorkshopDefaults): charges, margin, failures, fee and electricity price.</summary>
    public void ApplyWorkshop(WorkshopEstimateSettings? settings)
    {
        settings ??= new WorkshopEstimateSettings(new());
        var printer = Printer;
        RestoreV2(new(EngineVersion: 2, V2: settings.Options));
        Printer = printer;
        Kwh = Exact(settings.ElectricityPricePerKwh);
        Margin = Exact(settings.MarginPercent); Failure = Exact(settings.FailureRatePercent); Fee = Exact(settings.PieceFee);
        ApplyPrinter();
        RecalculateElectricity();
    }

    /// <summary>A new estimate (ResetEstimate_Click): the filament and the printer in use are kept for the next quote.</summary>
    public void Reset(WorkshopEstimateSettings? settings, FilamentProfile? firstFilament)
    {
        Name = DefaultName; Scope = 0; Project = null;
        Filament ??= firstFilament;
        Weight = "100"; Hours = "2"; Rate = "2"; Kwh = "0,25"; Quantity = "1"; Fee = "5"; DataMode = 0;
        Electricity = Design = Labor = PostProcessing = Consumables = Packaging = Misc = Discount = Shipping = "0";
        Margin = "30"; Failure = "5";
        Loaded = null; IsDuplicate = false; PrintDataEntered = false;
        ApplyWorkshop(settings);
        MaterialPrice = Exact(Filament?.PricePerKg ?? 0);
        ReadDuration();
    }

    /// <summary>Opens a saved estimate (TryLoadEstimate).</summary>
    public void Load(EstimateProfile estimate, IEnumerable<FilamentProfile> filaments, IEnumerable<ProjectSummary> projects, IEnumerable<PrinterProfile> printers)
    {
        PrintDataEntered = true; IsDuplicate = false;
        var inputs = estimate.Inputs;
        Loaded = estimate;
        Name = estimate.Name;
        Scope = EstimateScopeRules.IsModellingOnly(estimate) ? 1 : 0;
        Project = projects.FirstOrDefault(p => p.Reference == estimate.ProjectReference && p.ClientFolderName == estimate.ClientName);
        Filament = filaments.FirstOrDefault(f => $"{f.Brand} {f.Name}" == estimate.FilamentName);
        Weight = Exact(estimate.WeightGrams); Hours = Exact(estimate.MachineHours); Rate = Exact(estimate.MachineHourlyRate);
        Kwh = Exact(inputs.V2?.Production?.PricePerKwh ?? .25m);
        Quantity = inputs.Quantity.ToString(CultureInfo.InvariantCulture);
        Fee = Exact(inputs.MinimumPerPiece);
        DataMode = inputs.PrintDataForWholeOrder ? 1 : 0;
        Electricity = (inputs.PrintDataForWholeOrder ? inputs.ElectricityCost : inputs.ElectricityCost / Math.Max(1, inputs.Quantity)).ToString("0.00", French);
        Margin = Exact(inputs.MarginPercent); Failure = Exact(inputs.FailureRatePercent); Discount = Exact(inputs.DiscountPercent);
        Printer = inputs.V2?.Production?.PrinterId is { } id ? printers.FirstOrDefault(p => p.Id == id) : null;
        RestoreV2(inputs);
        if (inputs.V2?.Production is { } production)
        {
            Weight = Exact(production.WeightGrams); Hours = Exact(production.HoursPerRun);
            Rate = Exact(production.MachineHourlyRate); Electricity = Exact(production.ManualElectricityCost);
        }
        ReadDuration();
    }

    // ───── Calculation (CalculateEstimate + ReadEstimateV2) ─────

    /// <returns>The inputs and the price, or the message to show.</returns>
    public (EstimateInputs? Inputs, EstimateResult? Result, string? Error) Calculate()
    {
        var modellingOnly = IsModellingOnly;
        var internalPrinting = InternalPrinting;
        if (internalPrinting && DurationInvalid) return (null, null, "Corrigez la durée : heures entières et minutes inférieures à 60.");
        if (internalPrinting && Filament is null && !(IsV2 && Loaded?.Inputs.V2?.Production is not null))
            return (null, null, "Choisissez un filament, ou ajoutez-en un avec « Nouveau filament ».");
        if (!int.TryParse(modellingOnly ? "1" : Quantity?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var quantity) || quantity < 1)
            return (null, null, "La quantité de pièces doit être un nombre entier d’au moins 1.");
        if (!TryValue(Fee, out var minimumPerPiece) || minimumPerPiece < 0) return (null, null, "Le forfait minimum par pièce doit être un montant positif.");
        if (!TryValue(internalPrinting ? Weight : "0", out var grams) || !TryValue(internalPrinting ? Hours : "0", out var hours)
            || !TryValue(IsOutsourced ? "0" : Rate, out var rate) || !TryValue(IsOutsourced ? "0" : Kwh, out var pricePerKwh) || !TryValue(IsOutsourced ? "0" : Electricity, out var electricity)
            || !TryValue(Design, out var design) || !TryValue(Labor, out var labor) || !TryValue(PostProcessing, out var postProcessing) || !TryValue(Consumables, out var consumables)
            || !TryValue(Packaging, out var packaging) || !TryValue(Misc, out var misc) || !TryValue(Margin, out var margin) || !TryValue(Failure, out var failure) || !TryValue(Discount, out var discount)
            || grams < 0 || hours < 0 || rate < 0 || pricePerKwh < 0 || electricity < 0 || design < 0 || labor < 0 || postProcessing < 0 || consumables < 0 || packaging < 0 || misc < 0)
            return (null, null, "Saisissez des montants positifs, avec une virgule ou un point.");
        try
        {
            var printFactor = DataMode == 1 ? 1 : quantity; // weight and time already cover every piece when entered for the whole order
            var machineCost = modellingOnly ? 0m : hours * rate * printFactor;
            var automaticElectricity = FleetPowerWatts is > 0;
            // the field keeps what the user typed (per piece or for the whole order); the stored cost is always the total
            var electricityCost = modellingOnly ? 0m : automaticElectricity ? PrinterCostCalculator.ElectricityCost(FleetPowerWatts, hours * printFactor, pricePerKwh) : electricity * printFactor;
            var inputs = new EstimateInputs(
                MaterialCost: modellingOnly || IsV2 ? 0m : Filament!.PricePerKg * grams * printFactor / 1000m, MachineCost: IsV2 ? 0 : machineCost, ElectricityCost: IsV2 ? 0 : electricityCost,
                DesignCost: design, LaborCost: labor, PostProcessingCost: postProcessing, ConsumablesCost: consumables,
                PackagingShippingCost: packaging, MiscCost: misc, MarginPercent: margin, FailureRatePercent: failure, DiscountPercent: discount,
                Quantity: modellingOnly ? 1 : quantity, MinimumPerPiece: modellingOnly ? 0m : minimumPerPiece, PrintDataForWholeOrder: internalPrinting && DataMode == 1,
                EngineVersion: IsV2 ? 2 : 1, V2: IsV2 ? ReadV2(modellingOnly, grams, hours, rate, pricePerKwh, electricity) : null);
            return (inputs, EstimateCalculator.Calculate(inputs), null);
        }
        catch (Exception exception) when (exception is ArgumentException or OverflowException)
        {
            return (null, null, exception is OverflowException ? "Les valeurs saisies sont trop élevées pour calculer ce devis." : exception.Message);
        }
    }

    private EstimateV2Options ReadV2(bool modellingOnly, decimal grams, decimal hours, decimal rate, decimal pricePerKwh, decimal electricity)
    {
        EstimateProduction? production = null;
        if (!modellingOnly && !IsOutsourced)
        {
            if (!int.TryParse(Capacity, out var capacity) || capacity < 0) throw new ArgumentException("Le nombre de pièces par plateau doit être un entier positif ou 0 pour l’ensemble complet.");
            var allocations = Machines.Select(a => new EstimateMachineAllocation(a.Name ?? "Machine", Number(a.Hours), Number(a.Rate), Number(a.Maintenance), PowerOf(a.Power), a.PrinterId)).ToArray();
            production = new(grams, Number(ExtraGrams), WeightIncludesSupports, hours, Number(MaterialPrice), rate,
                Number(Maintenance), PowerOf(Power), pricePerKwh, electricity, capacity, allocations.Length == 0 ? null : allocations, Printer?.Name, Printer?.Id);
        }
        var f = Frequencies;
        return new(production, ReadCharges(), PricingMode, FeeKind, string.IsNullOrWhiteSpace(Commercial) ? null : Number(Commercial), GeneralFixedCost,
            f[0], f[1], f[2], f[3], f[4], f[5],
            Costs.Select(c => new EstimateCostItem(c.Name ?? "Poste", Number(c.Amount), c.RepeatOnFailure ? CostFrequency.PerAttempt : CostFrequency.PerOrder, c.Enabled)).ToArray(), ChargePresetId,
            ComplementaryCostsAreTotals: true,
            Subcontracting: IsOutsourced ? new EstimateSubcontracting(Number(Purchase), Number(Transport), Supplier?.Trim()) : null,
            QuantityTiers: QuantityTiers, ShippingBilled: Number(Shipping));
    }

    // ───── Saving ─────

    public string SuggestedName()
    {
        if (Loaded is not null) return string.IsNullOrWhiteSpace(Name) ? Loaded.Name : Name.Trim();
        if (!string.IsNullOrWhiteSpace(Name) && Name != DefaultName) return Name.Trim();
        if (Scope == 1) return "Modélisation";
        if (IsOutsourced) return "Fabrication sous-traitée · " + Quantity + " pièces";
        return (Scope == 2 ? "Impression et modélisation" : "Impression 3D") + " · " + Quantity + (Quantity?.Trim() == "1" ? " pièce" : " pièces");
    }

    /// <summary>The estimate to store from a calculation (SaveEstimate_Click): a new one, an update, or a duplicate.</summary>
    public EstimateProfile ToProfile(EstimateInputs inputs, EstimateResult result)
    {
        TryValue(Weight, out var weight); TryValue(Hours, out var hours); TryValue(Rate, out var rate);
        var printerLabel = IsV2
            ? inputs.V2?.Production?.Allocations is { Count: > 0 } allocation ? string.Join(", ", allocation.Select(a => a.Name)) : inputs.V2?.Production?.PrinterName ?? EstimateScopeRules.FleetLabel
            : Loaded?.PrinterName ?? EstimateScopeRules.FleetLabel;
        var stored = EstimateScopeRules.ForSave(IsModellingOnly, Filament is null ? null : $"{Filament.Brand} {Filament.Name}", printerLabel, weight, hours, rate, Loaded);
        if (IsOutsourced) stored = ("Fabrication sous-traitée", string.IsNullOrWhiteSpace(Supplier) ? "Fournisseur externe" : Supplier.Trim(), 0m, 0m, 0m);
        var fresh = Loaded is null || IsDuplicate;
        return new EstimateProfile(fresh ? Guid.NewGuid() : Loaded!.Id, SuggestedName(), stored.Filament, stored.Printer, inputs, result,
            fresh ? DateTimeOffset.UtcNow : Loaded!.CreatedAt, stored.Grams, stored.Hours, stored.Rate,
            Project?.Reference ?? Loaded?.ProjectReference, Project?.ClientFolderName ?? Loaded?.ClientName, fresh ? 0 : Loaded!.Revision);
    }

    // ───── Drafts (same keys as the current version) ─────

    public Dictionary<string, string?> DraftFields() => new()
    {
        ["Name"] = Name, ["Quantity"] = Quantity, ["Weight"] = Weight, ["Hours"] = Hours, ["DurationHours"] = DurationHours, ["Minutes"] = DurationMinutes,
        ["Rate"] = Rate, ["Kwh"] = Kwh, ["Electricity"] = Electricity, ["Design"] = Design, ["Labor"] = Labor, ["Post"] = PostProcessing,
        ["Consumables"] = Consumables, ["Packaging"] = Packaging, ["Misc"] = Misc, ["Margin"] = Margin, ["Failure"] = Failure, ["Discount"] = Discount,
        ["Fee"] = Fee, ["Capacity"] = Capacity, ["ExtraGrams"] = ExtraGrams, ["MaterialPrice"] = MaterialPrice, ["Maintenance"] = Maintenance, ["Power"] = Power,
        ["SalesShare"] = SalesShare, ["BicShare"] = BicShare, ["Commercial"] = Commercial, ["Shipping"] = Shipping, ["Supplier"] = Supplier, ["Purchase"] = Purchase, ["Transport"] = Transport
    };

    private void SetField(string key, string? value)
    {
        value ??= "";
        switch (key)
        {
            case "Name": Name = value; break; case "Quantity": Quantity = value; break; case "Weight": Weight = value; break; case "Hours": Hours = value; break;
            case "DurationHours": DurationHours = value; break; case "Minutes": DurationMinutes = value; break; case "Rate": Rate = value; break; case "Kwh": Kwh = value; break;
            case "Electricity": Electricity = value; break; case "Design": Design = value; break; case "Labor": Labor = value; break; case "Post": PostProcessing = value; break;
            case "Consumables": Consumables = value; break; case "Packaging": Packaging = value; break; case "Misc": Misc = value; break; case "Margin": Margin = value; break;
            case "Failure": Failure = value; break; case "Discount": Discount = value; break; case "Fee": Fee = value; break; case "Capacity": Capacity = value; break;
            case "ExtraGrams": ExtraGrams = value; break; case "MaterialPrice": MaterialPrice = value; break; case "Maintenance": Maintenance = value; break; case "Power": Power = value; break;
            case "SalesShare": SalesShare = value; break; case "BicShare": BicShare = value; break; case "Commercial": Commercial = value; break; case "Shipping": Shipping = value; break;
            case "Supplier": Supplier = value; break; case "Purchase": Purchase = value; break; case "Transport": Transport = value; break;
        }
    }

    public EstimateDraft ToDraft(Guid id, EstimateInputs? inputs, EstimateResult? result)
    {
        var f = Frequencies;
        var options = new EstimateV2Options(Charges: QuoteCharges, PricingMode: PricingMode, FeeKind: FeeKind, GeneralFixedCost: GeneralFixedCost,
            DesignFrequency: f[0], LaborFrequency: f[1], PostProcessingFrequency: f[2], ConsumablesFrequency: f[3], PackagingFrequency: f[4], MiscFrequency: f[5],
            ChargePresetId: ChargePresetId, QuantityTiers: QuantityTiers);
        return new EstimateDraft(id, DateTimeOffset.UtcNow, DraftFields(), EngineVersion, Scope, DataMode, Filament, Printer, Project?.Reference, Project?.ClientFolderName,
            options, WeightIncludesSupports, Outsourced,
            Machines.Select(m => new DraftMachine(m.Name, m.Hours, m.Rate, m.Maintenance, m.Power, m.PrinterId)).ToArray(),
            Costs.Select(c => new DraftCost(c.Name, c.Amount, c.RepeatOnFailure, c.Enabled)).ToArray(), Loaded, inputs, result, ChargeCategory, IsDuplicate);
    }

    /// <summary>Restores a draft (RestoreEstimateDraft); the text that could not be parsed yet stays as typed.</summary>
    public void RestoreDraft(EstimateDraft draft, IEnumerable<ProjectSummary> projects, bool editingStillExists)
    {
        PrintDataEntered = true;
        Scope = draft.Scope;
        Filament = draft.Filament;
        RestoreV2(new(EngineVersion: draft.EngineVersion, V2: draft.Options));
        Loaded = draft.Editing;
        IsDuplicate = draft.IsDuplicate || draft.Editing is not null && !editingStillExists;
        ChargeCategory = Math.Clamp(draft.ChargeCategory, 0, 3);
        Project = projects.FirstOrDefault(p => p.Reference == draft.ProjectReference && p.ClientFolderName == draft.ClientName);
        DataMode = draft.DataMode;
        Printer = draft.Printer;
        WeightIncludesSupports = draft.IncludesSupports; Outsourced = draft.Outsourced;
        Machines.Clear();
        foreach (var m in draft.Machines) Machines.Add(new MachineRow { Name = m.Name ?? "Machine", Hours = m.Hours ?? "", Rate = m.Rate ?? "", Maintenance = m.Maintenance ?? "", Power = m.Power ?? "", PrinterId = m.PrinterId });
        Costs.Clear();
        foreach (var c in draft.Costs) Costs.Add(new CostRow { Name = c.Name ?? "Poste", Amount = c.Amount ?? "", RepeatOnFailure = c.Repeated, Enabled = c.Enabled });
        foreach (var (key, value) in draft.Fields) SetField(key, value);
        WriteDuration();
        RecalculateElectricity();
    }
}
