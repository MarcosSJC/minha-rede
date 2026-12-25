using System.Security.Cryptography;

namespace MinhaRede;

/// <summary>Nesta versão o iPhone não guarda senha nenhuma: quem fala com o roteador e com os Decos é o PC.</summary>
internal static class Cofre
{
  internal static byte[] Fechar (byte[] claro) => throw new CryptographicException ("No iPhone, as senhas ficam no PC.");
  internal static byte[] Abrir (byte[] cifrado) => throw new CryptographicException ("No iPhone, as senhas ficam no PC.");
}
