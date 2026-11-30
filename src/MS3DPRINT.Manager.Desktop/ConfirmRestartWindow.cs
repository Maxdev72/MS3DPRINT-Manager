using Avalonia.Controls;

namespace MS3DPRINT.Manager.Desktop;

/// <summary>After an unexpected program error: restart from what is saved (recommended) or carry on.</summary>
public sealed class ConfirmRestartWindow : DialogWindow
{
    public ConfirmRestartWindow(string detail)
    {
        Title = "Erreur inattendue"; Width = 540; Height = 300; MinWidth = 420;
        var restart = new Button { Content = "Redémarrer le logiciel" };
        restart.Click += (_, _) => Close(true);
        var stay = new Button { Content = "Continuer quand même" };
        stay.Click += (_, _) => Close(false);
        Layout("Redémarrer pour repartir sur des données sûres ?",
            "Une opération s’est arrêtée au milieu à cause d’une erreur du logiciel (" + detail + "). Ce qui est déjà enregistré est conservé ; "
            + "redémarrer évite qu’un prochain enregistrement reparte de données à moitié modifiées. Le détail est dans erreurs.log.",
            [], restart, stay);
    }
}
