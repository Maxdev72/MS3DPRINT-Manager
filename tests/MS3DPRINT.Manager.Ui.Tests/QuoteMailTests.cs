using MS3DPRINT.Manager.Services;

namespace MS3DPRINT.Manager.Ui.Tests;

public sealed class QuoteMailTests
{
    [Fact]
    public void ReplyChainHasPriorityOverSubjectAndIgnoresErasedRequests()
    {
        var state = new QuoteInbox.State();
        foreach (var reference in new[] { "MS3-F7A2", "MS3-893B" })
        {
            var quote = new QuoteInbox.Quote(reference, 0, "Impression", "Essai", "essai@example.invalid", "", "", "",
                "devis_envoye", "", 0, "", 1, []);
            state.Items.Add(reference, new QuoteInbox.LocalQuote(quote, []));
        }
        state.Mail.Add(new QuoteInbox.QuoteMail("one@ms3dprint.fr", "MS3-F7A2", "atelier@example.invalid",
            "Devis", "", DateTimeOffset.UtcNow, "sent"));
        Assert.Equal("MS3-F7A2", QuoteInbox.MatchMail(state, "Re: [MS3-893B] Devis", ["one@ms3dprint.fr"]));
        Assert.Equal("MS3-893B", QuoteInbox.MatchMail(state, "Re: [ms3-893b] Devis", []));
        state.Items.Remove("MS3-F7A2");
        Assert.Null(QuoteInbox.MatchMail(state, "Re: [MS3-F7A2] Devis", ["one@ms3dprint.fr"]));
        Assert.Null(QuoteInbox.MatchMail(state, "Message sans rapport", []));
    }
}
