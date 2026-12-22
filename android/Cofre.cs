using Android.Security.Keystore;
using Java.Security;
using Javax.Crypto;
using Javax.Crypto.Spec;

namespace MinhaRede;

/// <summary>Cifra as senhas com uma chave guardada no cofre do próprio celular (Android Keystore). Ela não sai do aparelho.</summary>
internal static class Cofre
{
  private const string Nome = "minharede-senhas";

  private static IKey Chave ()
  {
    var ks = KeyStore.GetInstance ("AndroidKeyStore")!;
    ks.Load (null);
    if (ks.GetKey (Nome, null) is IKey k) return k;
    var g = KeyGenerator.GetInstance (KeyProperties.KeyAlgorithmAes, "AndroidKeyStore")!;
    g.Init (new KeyGenParameterSpec.Builder (Nome, KeyStorePurpose.Encrypt | KeyStorePurpose.Decrypt)
        .SetBlockModes (KeyProperties.BlockModeGcm)!.SetEncryptionPaddings (KeyProperties.EncryptionPaddingNone)!.SetKeySize (256)!.Build ());
    return g.GenerateKey ()!;
  }

  internal static byte[] Fechar (byte[] claro)
  {
    var c = Cipher.GetInstance ("AES/GCM/NoPadding")!;
    c.Init (CipherMode.EncryptMode, Chave ());
    var iv = c.GetIV ()!;
    return [(byte)iv.Length, .. iv, .. c.DoFinal (claro)!];
  }

  internal static byte[] Abrir (byte[] cifrado)
  {
    try
    {
      var n = cifrado[0];
      var c = Cipher.GetInstance ("AES/GCM/NoPadding")!;
      c.Init (CipherMode.DecryptMode, Chave (), new GCMParameterSpec (128, cifrado[1..(1 + n)]));
      return c.DoFinal (cifrado[(1 + n)..])!;
    }
    catch (Exception e) when (e is Java.Lang.Exception or IndexOutOfRangeException)
    {
      throw new System.Security.Cryptography.CryptographicException ("Não consegui abrir a senha guardada.");
    }
  }
}
