using MS3DPRINT.Manager.Core.Estimates;
using MS3DPRINT.Manager.Core.Filaments;
using MS3DPRINT.Manager.Desktop.Estimates;
using MS3DPRINT.Manager.Ui.Components.Estimates;

namespace MS3DPRINT.Manager.Ui.Tests;

public sealed class QuantityPricingFormTests : BunitContext
{
    public QuantityPricingFormTests() => JSInterop.Mode = JSRuntimeMode.Loose;

    private static EstimateInputs Inputs()
    {
        var pla = new FilamentProfile(Guid.NewGuid(), "Bambu", "Basic", "PLA", 20m, false, DateTimeOffset.Now, DateTimeOffset.Now);
        var form = new EstimateForm { Filament = pla };
        form.Reset(null, pla);
        return form.Calculate().Inputs!;
    }

    [Fact]
    public void Kept_discounts_are_returned_and_a_wrong_one_is_refused()
    {
        IReadOnlyList<QuantityPriceTier>? kept = null; var done = false;
        var form = Render<QuantityPricingForm>(p => p.Add(f => f.Input, Inputs()).Add(f => f.OnDone, t => { kept = t; done = true; }));
        Assert.Equal(5, form.FindAll(".tier").Count);

        form.FindAll(".tier input")[1].Change("150");
        form.Find("[data-primary]").Click();
        Assert.False(done);
        Assert.Equal("Vérifiez les quantités et les remises (0 à 100 %).", form.Find(".field-error").TextContent);

        form.FindAll(".tier input")[1].Change("7,5");
        form.Find("[data-primary]").Click();
        Assert.True(done);
        Assert.Equal(7.5m, kept!.Single(t => t.Quantity == 5).DiscountPercent);
    }
}
