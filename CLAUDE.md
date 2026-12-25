# Minha Rede: manual do projeto

App que mostra quem está na rede de casa. Windows (C#/.NET 10, WinForms + WebView2) e Android (mesmo código e mesma tela).
O que ele faz está no README.md. Aqui está como trabalhar nele.

**Este arquivo é público (GitHub).** Nada de MAC, IP de fora, nome de pessoa ou senha aqui. O que é particular da casa e do dono fica em `CLAUDE.local.md`, que o git ignora. Leia os dois.

## Onde fica cada coisa

- `MinhaRede/tela.html`: a interface inteira, usada no PC e no celular. No Android a página ganha a classe `celular` no `<html>`.
- `MinhaRede/Vigia.cs`: regras (quem é novo, quem saiu, quando avisar). Não toca na rede, por isso é o que os testes cobrem.
- `MinhaRede/Vigilante.cs`: o laço que varre a rede, junta tudo e monta o `Retrato` que a tela desenha.
- `Roteador.cs` (TP-Link ER605), `Decos.cs` (TP-Link Deco M4), `Internet.cs` (quedas), `Escuta.cs` e `Descoberta.cs` (pistas), `Identificacao.cs` (palpite do que é), `Sincronia.cs` (PC e celular), `Copia.cs`, `Cofre.cs` (senhas).
- `android/`: o que é só do Android; o resto vem por link de `MinhaRede/`.
- `ios/`: a casca do iPhone. Primeira versão: só mostra a tela do PC e leva para ele o que mudar; não vigia nem guarda senha.
- `testes/`: testes das regras, o roteador falso e o PC falso (`pc_falso/`, casa inventada, para testar o celular).
- `local/` (fora do git): scripts de teste com a tela e dados de exemplo.
- Dados do app instalado: `%APPDATA%\MinhaRede`. No Android: `/sdcard/Android/data/br.minharede.app/files`.

## Regras do app

- **Tela x registro.** `Dados.Online` é o que a tela mostra: cinza com 5 min sem resposta. `Ficha.Presente` é a saída confirmada, que vai para o Histórico e os alarmes. O menu principal e o gráfico da ficha têm que concordar, e o gráfico nunca finge que o aparelho está conectado.
- **Celular dormindo** não responde, mas o Deco ainda o vê: conta como presente (`Vigia.SomarDecos`). Saída confirmada: 5 min calado e duas leituras seguidas dos Decos sem ele; sem os Decos, meia hora.
- **Meia hora na ficha.** Sair e voltar em até 35 min (`PAUSA` em tela.html) não zera o "Conectado desde". Os dados brutos continuam gravados.
- **Com o PC por perto**, o celular mostra a tela do PC e não vigia. Sem o PC, vigia sozinho e depois manda os eventos.
- **Cadastro:** vence a edição mais nova (`Ficha.Editado`, sempre hora local; em UTC ela fica "no futuro" e trava as próximas edições).
- **Cortar a internet:** só com o toque do dono, nunca por conta própria. Nunca este PC, o roteador ou os Decos.
- Nunca afirmar que um aparelho é intruso: dizer o que se sabe e o grau de certeza.
- IP, MAC e modelo sempre à vista, sem "detalhes técnicos" escondidos.
- Sem notificação fixa no Android.
- Senhas: só o dono digita, no próprio app. Nunca insistir com senha errada (o roteador bloqueia).

## Compilar, testar e instalar

Testes das regras: `dotnet run` em `testes/`; no fim tem que aparecer TUDO CERTO.
Testes do roteador: subir `roteador_falso.py <porta> <cert> <chave>` com um certificado temporário e rodar `dotnet run -- roteador https://127.0.0.1:<porta>`.

Instalar no PC:
1. Subir `<Version>` em `MinhaRede/MinhaRede.csproj`.
2. `dotnet publish -c Release` em `MinhaRede/`.
3. `C:\MinhaRede.exe --sair` e esperar o processo sumir de verdade (tempo fixo já deixou o arquivo preso).
4. Copiar o exe de `bin/Release/net10.0-windows/win-x64/publish/` para `C:\MinhaRede.exe`.
5. Abrir com `explorer.exe C:\MinhaRede.exe` e conferir que há uma instância só.

Instalar no celular: `dotnet build -c Debug` em `android/`, depois `adb install -r` do `br.minharede.app-Signed.apk`. No Git Bash, usar `MSYS_NO_PATHCONV=1`.

Gerar o IPA do iPhone: só num Mac. O caminho mais rápido é o Codemagic (`codemagic.yaml`, começa pelo site, com o que está na `main` do GitHub). De reserva, `gh workflow run iphone.yml` monta no GitHub o que está na `main` de lá, testa no iPhone simulado e entrega dois pacotes: `ipa` (sem assinatura, o dono assina) e `fotos`. O iPhone precisa do arquivo `sync.key` do PC, que nunca vai dentro do app nem para o git.

Conferir a tela: a versão Debug abre a porta 9333 (CDP). `local/abrir_teste.sh` troca o app instalado pelo de teste, `node local/cdp.mjs saida.png "<js>"` roda e fotografa, `local/fechar_teste.sh` volta o instalado. Nunca deixar o instalado e o de teste abertos juntos.

## Armadilhas já conhecidas

- **ER605:** login RSA, precisa de `Referer`, uma sessão por vez. `mac_filter?form=mode` devolve `interfaces` como lista, mas no `set` só aceita texto (`"WAN"`); lista dá código 4004. Para apagar da lista, a chave é o **nome** da entrada. Código 700 sem contagem de tentativas é recusa passageira.
- **Deco M4:** só o Deco principal responde por todos, e a lista tem que ser pedida Deco por Deco. Uma sessão por vez: duas ao mesmo tempo dão erro de cifra (padding). Só lista quem está conectado agora. Este modelo não tem "Preferência de conexão".
- **Android:** sem acesso a MAC. O `Ping` do .NET derruba o app; usar o do Java. Com a tela apagada, o Doze corta a rede do app, então a sincronia só acontece nas janelas do sistema ou ao abrir o app.
- **iPhone:** o iOS não deixa vigiar com o app fechado, não mostra MAC e pede permissão para a rede local. O .NET do iPhone só monta com o Xcode da mesma versão: o par está fixo em `.github/workflows/iphone.yml`.
- **tela.html:** muitas funções estão em uma linha só; comentário `//` no meio engole o resto. Usar `/* */`.
- Medir se os quadros ganharam barra de rolagem depois de mudar o desenho.

## Git

- `main` é a única branch que pode ir para o GitHub. **Nunca enviar `historico-local`** (tem dados reais).
- Commits são locais. Só enviar com o pedido do dono e depois de conferir que não entram MAC real, nome da família nem `sync.key`.
