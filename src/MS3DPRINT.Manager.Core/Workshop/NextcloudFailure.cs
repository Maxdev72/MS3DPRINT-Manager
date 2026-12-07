using System.Net;
using System.Security.Authentication;

namespace MS3DPRINT.Manager.Core.Workshop;

/// <summary>Turns a failed Nextcloud sign-in into a French sentence that names the real cause.</summary>
public static class NextcloudFailure
{
    public static string Describe(Exception exception, string host)
    {
        if (exception is HttpRequestException { StatusCode: HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden })
            return "Identifiant ou mot de passe incorrect. Si la double authentification est active, utilisez « Se connecter avec le navigateur ».";
        for (var inner = exception; inner is not null; inner = inner.InnerException)
            // Android reports it with its own Java exception (SSLHandshakeException: trust anchor not found).
            if (inner is AuthenticationException || inner.GetType().Name.StartsWith("SSL", StringComparison.Ordinal)
                || inner.Message.Contains("CertPath", StringComparison.Ordinal))
                return "Le certificat de " + host + " a été refusé par le téléphone. Vérifiez la date du téléphone, ou qu’aucun antivirus ou proxy n’intercepte la connexion.";
            else if (inner is System.Net.Sockets.SocketException { SocketErrorCode: System.Net.Sockets.SocketError.HostNotFound or System.Net.Sockets.SocketError.NoData })
                return "Adresse " + host + " introuvable sur ce réseau. Vérifiez le Wi-Fi ou les données mobiles, et le « DNS privé » du téléphone.";
        return exception switch
        {
            OperationCanceledException => host + " ne répond pas (délai dépassé). Vérifiez le réseau et réessayez.",
            HttpRequestException { StatusCode: null } => host + " ne répond pas. Vérifiez le réseau et réessayez.",
            HttpRequestException http => host + " a répondu par une erreur " + (int)http.StatusCode.GetValueOrDefault() + ". Réessayez plus tard.",
            ArgumentException or IOException or InvalidDataException => exception.Message,
            System.Xml.XmlException => "Réponse de " + host + " illisible. Réessayez.",
            _ => "Erreur inattendue (" + exception.GetType().Name + ") : " + exception.Message
        };
    }
}
