using MS3DPRINT.Manager.Ui.Components.Inventory;

namespace MS3DPRINT.Manager.Ui.Tests;

public sealed class InventoryFormTests : BunitContext
{
    public InventoryFormTests() => JSInterop.Mode = JSRuntimeMode.Loose;

    private static void Fill(IRenderedComponent<PrinterForm> form, int index, string value) => form.FindAll(".drawer input")[index].Change(value);

    [Fact]
    public void Printer_needs_brand_and_model()
    {
        PrinterForm.Result? done = null;
        var form = Render<PrinterForm>(p => p.Add(f => f.OnDone, r => done = r));

        form.Find("[data-primary]").Click();

        Assert.Null(done);
        Assert.Equal("Renseignez la marque et le modèle de l’imprimante.", form.Find(".field-error").TextContent);
    }

    [Fact]
    public void Amortisation_is_price_over_years_times_hours()
    {
        PrinterForm.Result? done = null;
        var form = Render<PrinterForm>(p => p.Add(f => f.OnDone, r => done = r));
        Fill(form, 0, "Bambu Lab"); Fill(form, 1, "P1S");
        form.FindAll(".drawer input")[2].Input("800");
        form.FindAll(".drawer input")[4].Input("4");
        form.FindAll(".drawer input")[5].Input("1000");

        Assert.Contains("Amortissement : 0,2 €/h", form.Markup);
        form.Find("[data-primary]").Click();
        Assert.Equal(0.2m, done!.Profile.HourlyRate);
        Assert.Equal("Bambu Lab P1S", done.Profile.Name);
        Assert.Null(done.Connection);
    }

    [Fact]
    public void A_partial_live_link_is_refused()
    {
        PrinterForm.Result? done = null;
        var form = Render<PrinterForm>(p => p.Add(f => f.OnDone, r => done = r));
        Fill(form, 0, "Bambu Lab"); Fill(form, 1, "A1");
        form.Find("input[type=checkbox]").Change(true);
        form.FindAll(".drawer input")[^3].Change("192.168.1.50");
        form.FindAll(".drawer input")[^2].Change("01S-ABC!");

        form.Find("[data-primary]").Click();

        Assert.Null(done);
        Assert.Equal("Le numéro de série ne contient que des lettres et des chiffres.", form.Find(".field-error").TextContent);
    }

    [Fact]
    public void Filament_needs_a_valid_price()
    {
        FilamentForm.Values? done = null;
        var form = Render<FilamentForm>(p => p.Add(f => f.OnDone, v => done = v));
        form.FindAll(".drawer input")[0].Change("Bambu");
        form.FindAll(".drawer input")[1].Change("Basic");
        form.FindAll(".drawer input")[4].Change("douze");

        form.Find("[data-primary]").Click();
        Assert.Null(done);

        form.FindAll(".drawer input")[4].Change("24,90");
        form.Find("[data-primary]").Click();
        Assert.Equal(24.90m, done!.PricePerKg);
    }
}
