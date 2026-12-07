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
    public void Settings_has_no_accounting_or_company_section_and_every_tab_has_cards()
    {
        var tabs = Pages.Settings.Sections.Select(t => t.Key).ToArray();
        Assert.DoesNotContain("entreprise", tabs);
        Assert.All(tabs, tab => Assert.Contains(Pages.Settings.Cards.Values, c => c.Section == tab));
        Assert.All(Pages.Settings.Cards.Values, c => Assert.Contains(c.Section, tabs));
        Assert.DoesNotContain(Pages.Settings.Cards.Values, c => c.Words.Contains("Seuils") || c.Words.Contains("chiffre d’affaires", StringComparison.OrdinalIgnoreCase) || c.Words.Contains("Mon entreprise"));
    }
}
