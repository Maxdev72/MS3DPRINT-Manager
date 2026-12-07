using System.Reflection;
using Microsoft.AspNetCore.Components;

namespace MS3DPRINT.Manager.Ui.Tests;

public sealed class AccountingRemovedTests
{
    private static readonly string[] Retired = ["achats", "recettes"];

    [Fact]
    public void The_menu_has_no_accounting_entry()
    {
        var routes = Navigation.Groups.SelectMany(g => g).Select(e => e.Route);
        Assert.Empty(routes.Intersect(Retired));
    }

    [Fact]
    public void No_page_answers_the_retired_accounting_routes()
    {
        var pages = typeof(Navigation).Assembly.GetTypes()
            .SelectMany(t => t.GetCustomAttributes<RouteAttribute>())
            .Select(r => r.Template.Trim('/').ToLowerInvariant());
        Assert.Empty(pages.Intersect(Retired));
    }

    [Fact]
    public void Settings_mentions_neither_thresholds_nor_turnover()
    {
        var ui = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "MS3DPRINT.Manager.Ui"));
        var text = File.ReadAllText(Path.Combine(ui, "Pages", "Settings.razor"));
        Assert.DoesNotContain("Seuils", text);
        Assert.DoesNotContain("chiffre d’affaires", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Mon entreprise", text);
        Assert.False(File.Exists(Path.Combine(ui, "Components", "Settings", "CompanyForm.razor")));
    }
}
