using System.Net;
using System.Security.Authentication;
using MS3DPRINT.Manager.Core.Workshop;

namespace MS3DPRINT.Manager.Core.Tests.Workshop;

public sealed class NextcloudFailureTests
{
    [Fact]
    public void A_refused_certificate_is_not_reported_as_an_offline_server()
    {
        var failure = new HttpRequestException("ssl", new AuthenticationException("chain"));
        Assert.StartsWith("Le certificat de cloud.test a été refusé", NextcloudFailure.Describe(failure, "cloud.test"));
    }

    [Fact]
    public void Android_certificate_refusal_is_recognised()
    {
        var failure = new HttpRequestException("Connection failure", new SSLHandshakeException("Trust anchor for certification path not found."));
        Assert.StartsWith("Le certificat de cloud.test a été refusé", NextcloudFailure.Describe(failure, "cloud.test"));
    }

    [Fact]
    public void An_unknown_address_is_named_as_such()
    {
        var failure = new HttpRequestException("hostname nor servname provided", new System.Net.Sockets.SocketException((int)System.Net.Sockets.SocketError.HostNotFound));
        Assert.StartsWith("Adresse cloud.test introuvable", NextcloudFailure.Describe(failure, "cloud.test"));
    }

    private sealed class SSLHandshakeException(string message) : Exception(message);

    [Fact]
    public void Each_cause_gets_its_own_sentence()
    {
        Assert.Contains("ne répond pas", NextcloudFailure.Describe(new HttpRequestException("hors ligne"), "cloud.test"));
        Assert.Contains("délai dépassé", NextcloudFailure.Describe(new TaskCanceledException(), "cloud.test"));
        Assert.Contains("Identifiant ou mot de passe incorrect", NextcloudFailure.Describe(new HttpRequestException("", null, HttpStatusCode.Unauthorized), "cloud.test"));
        Assert.Contains("erreur 503", NextcloudFailure.Describe(new HttpRequestException("", null, HttpStatusCode.ServiceUnavailable), "cloud.test"));
        Assert.Equal("Nextcloud est introuvable à cette adresse.", NextcloudFailure.Describe(new IOException("Nextcloud est introuvable à cette adresse."), "cloud.test"));
        Assert.Equal("Erreur inattendue (NullReferenceException) : vide", NextcloudFailure.Describe(new NullReferenceException("vide"), "cloud.test"));
    }
}
