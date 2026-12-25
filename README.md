# Minha Rede

App para Windows que mostra quem está conectado na rede de casa, de um jeito bem visual, e avisa quando aparece um aparelho novo.

- Mapa da casa: celulares e relógios, computadores, TV e som, casa inteligente e impressoras, cada um com dono, IP e se está conectado agora.
- Desenho da rede: os modems das operadoras ligados por cabo ao roteador, e os cabos do roteador até cada Deco, com quantos aparelhos estão em cada um.
- Identifica os aparelhos pelo que eles mesmos dizem na rede (DHCP, mDNS, SSDP, NetBIOS) e pela base de fabricantes de placas.
- Alarmes: aparelho novo na rede e, por aparelho, quando ele entra ou sai. Aparelho calado aparece como desconectado em uns 5 minutos; celular dormindo continua conectado enquanto os Decos o virem no Wi-Fi.
- Internet: acompanha cada saída (por exemplo, duas operadoras num roteador com balanceamento) e registra quedas.
- TP-Link ER605 (opcional): com a senha do roteador, lê os nomes dos aparelhos e o estado de cada internet. Só muda algo quando você manda cortar (ou liberar) a internet de um aparelho, pelo MAC Filtering.
- TP-Link Deco (opcional): com a senha dos Decos, mostra se cada aparelho está no cabo ou no Wi-Fi (2,4 ou 5 GHz) e em qual Deco.
- As senhas ficam cifradas pelo Windows (DPAPI), só neste PC, em %APPDATA%\MinhaRede.
- Modo escuro opcional, escolhido em cada aparelho.
- Fica na área de notificação; opções para iniciar com o Windows e iniciar só como ícone.

iPhone (em teste): `ios/` mostra no celular a tela do PC. O IPA sem assinatura sai da ação "iPhone" do GitHub.

Feito em C# / .NET 10 com WinForms e WebView2.

Compilar:

    dotnet publish MinhaRede/MinhaRede.csproj -c Release

Testes:

    dotnet run --project testes
