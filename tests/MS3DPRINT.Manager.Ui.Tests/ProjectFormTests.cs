using MS3DPRINT.Manager.Core.Clients;
using MS3DPRINT.Manager.Core.Projects;
using MS3DPRINT.Manager.Ui.Components;
using MS3DPRINT.Manager.Ui.Components.Projects;

namespace MS3DPRINT.Manager.Ui.Tests;

public sealed class ProjectFormTests : BunitContext
{
    private static readonly ClientSummary[] Clients =
    [
        new("C:/atelier/01_CLIENTS/EPICERIE", "EPICERIE", "Épicerie du coin", "EP", ClientKind.Professional, null, 0),
        new("C:/atelier/01_CLIENTS/MPO", "MPO", "MPO France", "MF", ClientKind.Professional, null, 2)
    ];

    public ProjectFormTests() => JSInterop.Mode = JSRuntimeMode.Loose;

    [Fact]
    public void Creating_needs_a_client_then_a_name()
    {
        ProjectForm.Values? done = null;
        var form = Render<ProjectForm>(p => p.Add(f => f.Kind, ProjectForm.FormKind.Create).Add(f => f.Clients, Clients).Add(f => f.OnDone, v => done = v));

        form.Find("[data-primary]").Click();
        Assert.Equal("Choisissez un client.", form.Find(".field-error").TextContent);

        form.FindAll("input")[0].Input("epi");
        form.Find(".suggestion").Click();
        form.Find("[data-primary]").Click();
        Assert.Equal("Donnez un nom au projet.", form.Find(".field-error").TextContent);
        Assert.Null(done);
    }

    [Fact]
    public void Client_search_ignores_accents_and_case()
    {
        var select = Render<ClientSelect>(p => p.Add(f => f.Clients, Clients));

        select.Find("input").Input("epicerie DU");

        Assert.Single(select.FindAll(".suggestion"));
        Assert.Contains("EP", select.Find(".suggestion").TextContent);
    }

    [Fact]
    public void Typing_after_a_choice_cancels_it()
    {
        ClientSummary? chosen = null;
        var select = Render<ClientSelect>(p => p.Add(f => f.Clients, Clients).Add(f => f.ValueChanged, c => chosen = c));

        select.Find("input").Input("mpo");
        select.Find(".suggestion").Click();
        Assert.NotNull(chosen);
        select.Render(p => p.Add(f => f.Value, chosen));
        select.Find("input").Input("mpo x");

        Assert.Null(chosen);
    }

    [Fact]
    public void Duplicate_proposes_the_copy_name()
    {
        var project = new ProjectSummary("MPO", "C:/atelier/01_CLIENTS/MPO", "C:/atelier/01_CLIENTS/MPO/MF-2026-001_PLAQUE", "MF-2026-001", "MF-2026-001_PLAQUE", null);
        var form = Render<ProjectForm>(p => p.Add(f => f.Kind, ProjectForm.FormKind.Duplicate).Add(f => f.Project, project));

        Assert.EndsWith(" — copie", form.Find("input").GetAttribute("value"));
    }
}
