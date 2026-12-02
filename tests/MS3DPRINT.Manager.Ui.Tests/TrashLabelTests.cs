using MS3DPRINT.Manager.Ui.Pages;

namespace MS3DPRINT.Manager.Ui.Tests;

public sealed class TrashLabelTests
{
    [Theory]
    [InlineData("Projet : MF-2026-008", "Projet", "MF-2026-008")]
    [InlineData("Estimation : Devis essai", "Estimation", "Devis essai")]
    [InlineData("Fournisseur Essai Blazor", "Fournisseur", "Essai Blazor")]
    [InlineData("Calle d'arrêt_IC-2026-001.stl", "Fichier STL", "Calle d'arrêt_IC-2026-001.stl")]
    [InlineData("POT Pomme de pin", "Élément", "POT Pomme de pin")]
    public void Splits_the_kind_from_the_name(string label, string kind, string name)
        => Assert.Equal((kind, name), Trash.Describe(label));
}
