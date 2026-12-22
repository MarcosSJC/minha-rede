using System.Security.Cryptography;

namespace MinhaRede;

/// <summary>Cifra as senhas com a conta do Windows: só este usuário, neste PC, consegue abrir.</summary>
internal static class Cofre
{
  internal static byte[] Fechar (byte[] claro) => ProtectedData.Protect (claro, null, DataProtectionScope.CurrentUser);
  internal static byte[] Abrir (byte[] cifrado) => ProtectedData.Unprotect (cifrado, null, DataProtectionScope.CurrentUser);
}
