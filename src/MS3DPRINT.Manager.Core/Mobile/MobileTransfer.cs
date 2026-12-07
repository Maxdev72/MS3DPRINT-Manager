namespace MS3DPRINT.Manager.Core.Mobile;

/// <summary>Retries a copy only when the existing bytes are an interrupted prefix of the original.</summary>
public static class MobileTransfer
{
    public static async Task WriteVerifiedAsync(byte[] bytes, Func<Task<byte[]?>> read, Func<byte[], Task> write)
    {
        var existing = await read();
        if (existing is not null)
        {
            if (bytes.AsSpan().SequenceEqual(existing)) return;
            if (existing.Length >= bytes.Length || !bytes.AsSpan().StartsWith(existing))
                throw new IOException("Un fichier différent existe dans le dossier d’échange. La copie du téléphone est conservée.");
        }
        await write(bytes);
        var saved = await read();
        if (saved is null || !bytes.AsSpan().SequenceEqual(saved))
            throw new IOException("Le transfert est incomplet. La saisie reste sur le téléphone ; réessayez l’envoi.");
    }
}
