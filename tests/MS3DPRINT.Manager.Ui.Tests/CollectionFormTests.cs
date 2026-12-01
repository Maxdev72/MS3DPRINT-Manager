using MS3DPRINT.Manager.Ui.Components.Collections;

namespace MS3DPRINT.Manager.Ui.Tests;

public sealed class CollectionFormTests : BunitContext
{
    public CollectionFormTests() => JSInterop.Mode = JSRuntimeMode.Loose;

    [Theory]
    [InlineData("", "Donnez un nom à la collection.")]
    [InlineData("!!!", "Le nom doit contenir au moins une lettre ou un chiffre.")]
    public void New_collection_needs_a_usable_name(string name, string message)
    {
        CollectionForms.Values? done = null;
        var form = Render<CollectionForms>(p => p.Add(f => f.OnDone, v => done = v));

        form.Find("input").Input(name);
        form.Find("[data-primary]").Click();

        Assert.Null(done);
        Assert.Equal(message, form.Find(".field-error").TextContent);
    }

    [Fact]
    public void New_collection_shows_its_folder_and_returns_the_chosen_type()
    {
        CollectionForms.Values? done = null;
        var form = Render<CollectionForms>(p => p.Add(f => f.OnDone, v => done = v));

        form.Find("select").Change("06_FOURNISSEURS");
        form.Find("input").Input("  Pots décoratifs ");

        Assert.StartsWith("Dossier : ", form.Find(".code-preview").TextContent);
        form.Find("[data-primary]").Click();
        Assert.Equal("06_FOURNISSEURS", done!.Category);
        Assert.Equal("Pots décoratifs", done.Name);
    }
}
