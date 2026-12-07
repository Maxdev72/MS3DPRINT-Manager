namespace MS3DPRINT.Manager.Ui;

/// <summary>Pages of the side menu, grouped like the mockup B (Atelier, Production, Gestion), with the same names as the current application.</summary>
public static class Navigation
{
    public sealed record Entry(string Label, string Route, string Icon);

    public static readonly IReadOnlyList<IReadOnlyList<Entry>> Groups =
    [
        [
            new("Accueil", "", "home"),
            new("Demandes", "demandes", "file"),
            new("Projets", "projets", "folder"),
            new("Tâches", "taches", "check"),
            new("Calendrier", "calendrier", "calendar"),
            new("Clients", "clients", "users"),
            new("Collections", "collections", "grid"),
        ],
        [
            new("Imprimantes", "imprimantes", "printer"),
            new("Surveillance", "surveillance", "camera"),
            new("Filaments", "filaments", "spool"),
            new("Modèles 3D", "modeles", "search"),
            new("Rendu produit", "rendu", "cube"),
            new("Estimations", "estimations", "calc"),
        ],
        // Recettes et Achats mis de côté le 7 décembre 2026 : la comptabilité se fait dans Indy. Pages et données conservées.
        [
            new("Documents", "documents", "file"),
        ],
    ];

    public static readonly IReadOnlyList<Entry> Footer =
    [
        new("Corbeille", "corbeille", "trash"),
        new("Paramètres", "parametres", "sliders"),
    ];

    /// <summary>Pages reached from another page rather than from the menu.</summary>
    private static readonly IReadOnlyList<Entry> Other =
    [
        new("Visionneuse 3D", "visionneuse", "cube"),
        new("Visionneuse 3D", "essai-3d", "cube"),
        new("Dossiers", "dossiers", "folder"),
    ];

    public static Entry? Find(string route) =>
        Groups.SelectMany(g => g).Concat(Footer).Concat(Other).FirstOrDefault(e => e.Route == route.Split('?', '#')[0].Trim('/'));
}
