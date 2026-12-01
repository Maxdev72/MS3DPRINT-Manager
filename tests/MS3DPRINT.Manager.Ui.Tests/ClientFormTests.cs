using MS3DPRINT.Manager.Desktop.Clients;
using MS3DPRINT.Manager.Ui.Components.Clients;

namespace MS3DPRINT.Manager.Ui.Tests;

public sealed class ClientFormTests : BunitContext
{
    private sealed class FakeLookup : IClientLookup
    {
        public Task<IReadOnlyList<CompanySuggestion>> SearchCompaniesAsync(string query, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<CompanySuggestion>>([new("Atelier Dupont", "12345678900011", "3 rue des Lilas 72000 Le Mans")]);
        public Task<IReadOnlyList<AddressSuggestion>> SearchAddressesAsync(string query, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<AddressSuggestion>>([]);
    }

    public ClientFormTests() => JSInterop.Mode = JSRuntimeMode.Loose;

    [Fact]
    public void Individual_needs_first_and_last_name()
    {
        ClientCreateForm.Draft? done = null;
        var form = Render<ClientCreateForm>(p => p.Add(f => f.Lookup, new FakeLookup()).Add(f => f.OnDone, d => done = d));

        form.FindAll(".segmented button")[1].Click();
        form.FindAll(".drawer input")[0].Input("Jean");
        form.Find("[data-primary]").Click();

        Assert.Null(done);
        Assert.Equal("Renseignez le prénom et le nom du client.", form.Find(".field-error").TextContent);
    }

    [Fact]
    public void Code_preview_follows_the_name_and_avoids_used_codes()
    {
        var form = Render<ClientCreateForm>(p => p.Add(f => f.Lookup, new FakeLookup()).Add(f => f.UsedCodes, ["AD"]));

        form.Find(".drawer input").Input("Atelier Dupont");

        var preview = form.Find(".code-preview").TextContent;
        Assert.StartsWith("Code client attribué : AD", preview);
        Assert.NotEqual("Code client attribué : AD", preview);
    }

    [Fact]
    public void Company_suggestion_fills_siret_and_address()
    {
        ClientCreateForm.Draft? done = null;
        var form = Render<ClientCreateForm>(p => p.Add(f => f.Lookup, new FakeLookup()).Add(f => f.OnDone, d => done = d));

        form.Find(".drawer input").Input("Atelier Du");
        form.WaitForElement(".suggestion", TimeSpan.FromSeconds(3));
        form.Find(".suggestion").Click(); // found again: the list may have been drawn once more since
        form.WaitForAssertion(() => Assert.Empty(form.FindAll(".suggestion")), TimeSpan.FromSeconds(3));
        form.Find("[data-primary]").Click();

        Assert.True(done is not null, form.Markup);
        Assert.Equal("Atelier Dupont", done.Name);
        Assert.Equal("12345678900011", done.Siret);
        Assert.Equal("3 rue des Lilas 72000 Le Mans", done.Address);
        Assert.False(done.Individual);
    }

    [Fact]
    public void Form_confirms_on_enter_but_cancel_returns_nothing()
    {
        var cancelled = false;
        var form = Render<ClientCreateForm>(p => p.Add(f => f.Lookup, new FakeLookup()).Add(f => f.OnDone, d => cancelled = d is null));

        Assert.Equal("true", form.Find("dialog").GetAttribute("data-enter-confirms"));
        form.FindAll("button").First(b => b.TextContent == "Annuler").Click();

        Assert.True(cancelled);
    }
}
