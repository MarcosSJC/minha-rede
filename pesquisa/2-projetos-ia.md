# Quem já fez um monitor de rede doméstica com IA, e o que aproveitar

Pesquisa de 21/12/2026. Somente leitura: nada foi instalado, clonado nem testado.

**Como ler**
- **[Fato]**: verifiquei no repositório, na documentação ou na página citada.
- **[Autor diz]**: está no README do projeto; não testei.
- **[Inferência]**: conclusão minha.
- "N commits com Claude" = commits cujo texto traz `Co-Authored-By: Claude`, contados pela busca do GitHub em 21/12/2026. Prova uso de IA, não quanto do código ela escreveu. A ausência da marca também não prova que não houve IA.

## 1. Conclusão

1. **Já existe quase exatamente o que se quer, feito com Claude e nativo no Windows:** [mstras/lanlens](https://github.com/mstras/lanlens). Licença MIT, visual em anéis em volta do roteador, aviso de aparelho novo e identificação por IA. Contra: nasceu em 01/12/2026, tem 0 estrelas e quase nenhum uso real.
2. **No Windows, a peça-chave é a função `SendARP`**, já embutida no sistema. Dispensa administrador, driver e Docker. Quatro projetos com marca ou declaração de uso do Claude chegaram a ela: lanlens (mstras), netwatch-windows, NetScan (abarriuso) e sniff.
3. **As ferramentas famosas (NetAlertX, WatchYourLAN) não servem direto neste PC.** Precisam de Linux; o Docker no Windows não enxerga a rede local no nível necessário.
4. **Recomendação: construir um app próprio, pequeno, usando o lanlens (MIT) como referência de código e de visual.** Antes, vale ver o lanlens funcionando, se o usuário autorizar a instalação.
5. **Há evidência real de IA em bastantes projetos no GitHub, mas pouco relato de experiência.** Achei só um post em primeira pessoa sobre monitorar a rede com Claude Code. Nada útil no Reddit, Hacker News ou YouTube (seção 8).

## 2. Feitos com IA e que rodam nativamente no Windows

| Projeto | Datas, estrelas, licença | Evidência de IA | Visual |
|---|---|---|---|
| [mstras/lanlens](https://github.com/mstras/lanlens) | criado 01/12/2026, último push 03/12/2026, ★0, MIT | 20 commits com Claude, [desde o primeiro](https://github.com/mstras/lanlens/commit/b76cbc1a0d400b305a31538c433cbb3370920953) | **O melhor para este caso** |
| [abarriuso/netscan](https://github.com/abarriuso/netscan) | criado 18/08/2026, push 21/12/2026, ★0, GPL-2.0 | 55 commits com Claude; PRs com "Generated with Claude Code" ([exemplo](https://github.com/abarriuso/netscan/pull/33)) | Rico, mas técnico |
| [UncaughtTypeError/netwatch-windows](https://github.com/UncaughtTypeError/netwatch-windows) | criado e parado em 06/12/2026, ★0, **sem licença** | 17 commits com Claude | Página de status simples |
| [ossianericson/netsentinel](https://github.com/ossianericson/netsentinel) | criado 26/04/2026, push 20/12/2026, ★34, MIT | Pasta `.claude`, "Development Rules for AI Agents" e [regra](https://github.com/ossianericson/netsentinel/blob/main/.apm/instructions/session-workflow.instructions.md) dizendo que o autor usa vários agentes e proíbe creditá-los | Denso; 68 ferramentas |
| [0xCodez/bastion](https://github.com/0xCodez/bastion) | criado e parado em 30/10/2026, ★65, MIT | 8 commits com Claude, desde o primeiro | App de segurança do roteador; não vi a tela (o README ainda tem imagem provisória) |
| [HerbHall/IPScan](https://github.com/HerbHall/IPScan) | criado 25/01/2026, push 23/04/2026, ★0, MIT | 8 commits com Claude e `CLAUDE.md` | Janela WPF |
| [Anthony01M/sniff](https://github.com/Anthony01M/sniff-the-network-manager) | criado e parado em 10/08/2026, ★0, MIT | README: "entirely made by Claude Code" | App Tauri; não vi a tela |
| [W4N7ED/NetScan](https://github.com/W4N7ED/NetScan) | criado 13/11/2026, push 10/12/2026, ★0, sem licença | 11 commits com Claude | Scanner em janela, em francês |

### mstras/lanlens (não confundir com AlexRosbach/LanLens)
- **O que faz [Autor diz]:** substituto do Fing, para um ou vários locais. Quem está em casa, linha do tempo, saúde da internet, checagem de segurança, busca de câmeras, alertas (ntfy, Discord, e-mail).
- **Tecnologia [Fato]:** Go, com a interface em uma única página HTML embutida no programa.
- **Descoberta [Fato, li `arp_windows.go`]:** `SendARP`, 64 consultas ao mesmo tempo, com novas tentativas.
- **Identificação [Autor diz]:** fabricante pelo MAC (base offline), DNS reverso, mDNS, UPnP, portas e, opcionalmente, IA.
- **Visual [Fato, vi as capturas]:** roteador no centro e três anéis: equipamentos de rede, aparelhos das pessoas, coisas da casa. Ícones por tipo, halo no aparelho novo, avatares de "quem está aqui". As capturas usam rede simulada.
- **Windows [Fato]:** a versão 1.4.1 traz instalador `.exe` por usuário, sem administrador.
- **O que deu certo:** [versões 0.2 a 1.4.1](https://github.com/mstras/lanlens/releases) em cerca de três dias.
- **Problemas:** o próprio autor avisa que o programa viu poucas redes reais. Janelas de console piscavam no Windows (corrigido na 1.1.0). Atualiza-se sozinho pelo GitHub, o que exige confiar no autor.

### abarriuso/netscan
- **Tecnologia:** Python/FastAPI, SQLite, React.
- **Windows [Autor diz]:** funciona sem administrador (ping + tabela ARP) ou com ARP bruto como administrador; o monitor ao vivo usa `SendARP`.
- **Visual [Fato]:** "radar" com o roteador no centro e a distância igual à latência; mapa de endereços IP; tutorial guiado. Estilo de painel técnico, com muitos números.
- **Problemas, bem documentados pelo autor:**
  - [PR 33](https://github.com/abarriuso/netscan/pull/33): aparelhos oscilavam entre ligado e desligado, relatório ficou lento com 30 dias de dados, horários saíam errados por falta de fuso.
  - [PR 28](https://github.com/abarriuso/netscan/pull/28) e [PR 34](https://github.com/abarriuso/netscan/pull/34): qualquer site aberto no navegador podia controlar a API local; upload de logo sem senha; roubo de credenciais das integrações. E aparelhos **nunca** ficavam offline na configuração padrão, apesar dos testes existentes.

### netwatch-windows
O melhor texto sobre **como portar do Linux para o Windows** ([README](https://github.com/UncaughtTypeError/netwatch-windows)):
- `arp-scan` vira `SendARP`; `ping` vira `IcmpSendEcho`; nada de nmap ou Npcap. Uma rede doméstica leva cerca de 15 s [Autor diz].
- Confere o MAC do roteador antes de varrer, para não escanear a rede de um café ou da empresa.
- Notebook dormindo não marca todo mundo como offline.
- Banco fora do OneDrive, porque SQLite em pasta sincronizada pode dar problema.
- Só avisa com o PC ligado e com a sessão aberta.
- **Licença:** o projeto original não tem licença. Serve para aprender, **não para copiar código**.

### netsentinel
- Está na [Microsoft Store e no winget](https://github.com/ossianericson/netsentinel). Recursos avançados pedem Npcap e administrador.
- [Changelog](https://github.com/ossianericson/netsentinel/blob/main/CHANGELOG.md): celulares com MAC aleatório eram avisados como novos a cada troca de endereço. **É o falso intruso típico.**
- [Inferência] Exemplo do risco de deixar a IA crescer sem freio: cerca de 175 mil linhas para um único app.

### bastion
- Tela de "vigias" com Claude, ChatGPT ou Grok, por chave própria ou pela **assinatura já existente do Claude Code**. O código remove dados pessoais antes de enviar (seção 6).
- A lista de aparelhos só lê a tabela ARP, sem varrer; portanto tende a ver menos aparelhos [Inferência].

## 3. Feitos com IA, mas pensados para Linux, Docker ou outros sistemas

| Projeto | Evidência de IA | O que interessa | Windows? |
|---|---|---|---|
| [fxerkan/my_network_scanner (MyNeS)](https://github.com/fxerkan/my_network_scanner): ★15, MIT, push 15/12/2026 | 72 commits com Claude desde o [primeiro](https://github.com/fxerkan/my_network_scanner/commit/c5993233656782f170e18e21203dd6bb748810e1), `CLAUDE.md`, crédito no README | **Planta da casa**: arrastar aparelhos para os cômodos. Também cartões, grafo e topologia. Botão "Identify with AI". Python/Flask | Roda pelo código-fonte; tem suporte a `arp -a` e Npcap. Em Docker no Windows, descoberta reduzida |
| [rangulvers/argus](https://github.com/rangulvers/argus): ★2, MIT, push 08/05/2026 | 45 commits com Claude | Mapa, mapa de calor de risco, linha do tempo. nmap | Docker com rede do host; não confirmei uso nativo |
| [domo-monster/HomeSecurityAssistant](https://github.com/domo-monster/HomeSecurityAssistant): ★34, Apache-2.0, push 08/12/2026 | 16 commits com Claude | Tráfego e vulnerabilidades | Exige Home Assistant |
| [yo1t/egressview](https://github.com/yo1t/egressview): ★3, AGPL-3.0, push 21/12/2026 | 242 commits com Claude | Para onde o tráfego vai; IA com consentimento | Agente Windows só vê o próprio PC; a visão da casa usa roteador Yamaha/Cisco |
| [Tkd-Alex/netmap](https://github.com/Tkd-Alex/netmap): ★0, MIT, push 27/11/2026 | `CLAUDE.md` para assistentes; sem marca nos commits | Mapa por cômodo e ponto de acesso, lendo o roteador | Depende de Home Assistant e TP-Link |
| [WidAmi/wifi_monitor](https://github.com/WidAmi/wifi_monitor): ★0, MIT, 01/04/2026 | Os 4 commits com Claude; descrição diz "vibe coded" | Grafana + InfluxDB, lendo 4 pontos de acesso OpenWRT | Não: Linux |
| [Dashboard_EERO](https://github.com/EnricoFlammini/Dashboard_EERO): ★94, MIT, push 21/12/2026 | 83 commits com Claude | Painel para mesh Eero | Só para quem tem Eero |

**Relato em primeira pessoa:** David Mitchell conta no [blog](https://widami.github.io/2026/03/31/hello-world/) (31/03/2026) que montou o wifi_monitor em uma noite. O Claude Code descobriu os comandos, instalou o Docker e criou os painéis. O maior tropeço foi permissão: o serviço rodava como root e não achava a chave SSH. Ele mesmo diz que não é genérico.

**Parente próximo:** Matthew Haughey fez com o Claude um [painel da casa](https://a.wholelottanothing.org/how-to-vibe-code-your-own-custom-home-dashboard/) (09/04/2026). Não varre a rede. A lição serve: começar com uma página básica e somar **um recurso por vez**.

### Servidores MCP (perguntar ao Claude em vez de abrir um painel)
- [edgemcp / EdgeDefense](https://github.com/splashxmoon/edgemcp): ★0, MIT, push 14/10/2026, 16 commits com Claude. Python, sem administrador. Só leitura por decisão: não há botão "bloquear", porque uma ferramenta recém-instalada não deveria poder derrubar aparelhos.
- [mcp-homescan](https://github.com/aplaceforallmystuff/mcp-homescan): ★2, MIT, push 12/08/2026, 7 commits com Claude. Declara só macOS e Linux.
- [network-scanner-mcp](https://github.com/marc-shade/network-scanner-mcp): ★3, sem licença identificada, push 22/02/2026, 7 commits com Claude. Voltado a um cluster próprio.

### Caso à parte
O Canaltech noticiou em [27/10/2026](https://canaltech.com.br/inteligencia-artificial/prompt-do-claude-code-usa-notebook-para-encontrar-espioes-em-hoteis-e-airbnb/) um prompt de Claude Code, só leitura, para procurar câmeras em hotéis com arp-scan e nmap. A matéria ressalta que aparelho desconhecido **não é prova** de espionagem.

## 4. Projetos de referência que não nasceram de IA

| Projeto | Situação | IA? | Windows nativo? |
|---|---|---|---|
| [NetAlertX](https://github.com/netalertx/NetAlertX) (sucessor do Pi.Alert) | ★7.541, GPL-3.0, push 21/12/2026 | **Não nasceu com IA** (2021). Hoje aceita com [revisão obrigatória](https://github.com/netalertx/NetAlertX/blob/main/CONTRIBUTING.md); 23 commits com Claude | **Não.** A [documentação](https://github.com/netalertx/NetAlertX/blob/main/docs/DOCKER_COMPOSE.md) diz que Windows não é suportado |
| [WatchYourLAN](https://github.com/aceberg/WatchYourLAN) | ★7.682, MIT, última versão 2.1.4 de 10/09/2025 | Nenhuma evidência | **Não.** O autor [explica](https://github.com/aceberg/WatchYourLAN/issues/133) que depende do `arp-scan` do Linux |
| [Pi.Alert, fork leiweibau](https://github.com/leiweibau/Pi.Alert) | ★1.379, GPL-3.0, push 16/12/2026 | Nenhuma evidência | Não: Debian/Raspberry |
| [Pi.Alert original](https://github.com/pucherot/Pi.Alert) | ★2.784, GPL-3.0, parado desde 02/2024 | Nenhuma evidência | Não |
| [Scanopy](https://github.com/scanopy/scanopy) (ex-NetVisor) | ★6.117, AGPL-3.0, push 21/12/2026 | Claude em scripts de lançamento; origem do código não confirmada | Parte: o agente roda no Windows com [`SendARP`](https://github.com/scanopy/scanopy/blob/main/backend/src/daemon/discovery/service/network/arp/sendarp.rs); o servidor usa Docker |
| [Homelable](https://github.com/Pouzor/homelable) | ★5.998, MIT, push 21/12/2026 | **Indício:** o `.gitignore` do autor exclui `CLAUDE.md` e `.claude/`. As marcas que examinei são de colaboradores | Não: Docker ou Debian |
| [AlexRosbach/LanLens](https://github.com/AlexRosbach/LanLens) | ★154, MIT, push 20/12/2026 | Parcial: 8 commits com Claude e revisões do Copilot | Não: Docker em Linux |
| [Atlas](https://github.com/karam-ajaj/atlas) | ★1.352, MIT, push 05/07/2026 | Parcial: instruções do Copilot e 6 dos últimos 100 commits com ele | Não: Docker com rede do host |
| [whosthere](https://github.com/ramonvermeulen/whosthere) | ★2.482, Apache-2.0, push 17/12/2026 | Nenhuma evidência | Só terminal; não verifiquei Windows |
| [ahsanbhutta/wifi-scanner](https://github.com/ahsanbhutta/wifi-scanner) | ★10, MIT, push 25/11/2026 | **Nenhuma evidência** (só 7 commits; não dá para concluir) | **Sim**: um `.exe`, sem administrador, site em `127.0.0.1` |

- **NetAlertX:** arp-scan, ping, nmap e muitos plugins (Pi-hole, UniFi etc.); usa [regras por MAC, fabricante e nome](https://github.com/netalertx/NetAlertX/blob/main/docs/DEVICE_HEURISTICS.md) para adivinhar tipo e ícone. É a melhor fonte de lições. Se um dia houver um Raspberry Pi ligado 24 h, é o candidato óbvio.
- **wifi-scanner:** ótima receita simples em Node: ping em todos, tabela ARP, mDNS, UPnP, NetBIOS e nível de confiança com motivos. O visual é uma tabela escura, justamente o que o usuário **não** quer. A própria captura mostra 8 "novos aparelhos", vários com MAC aleatório: alarme inútil no primeiro dia.
- **Hackaday:** o [app Android da raspberry.tips](https://hackaday.com/2026/04/29/network-scanner-finds-every-raspberry-pi/) foi chamado de "vibe coded" por comentaristas. O que confirmei foram [2 commits com Claude](https://github.com/raspberry-tips/rpi-app/commit/a80ec82301ca17811d9ee94300f917970cb4c833), ambos no README.

## 5. Docker no Windows: por que evitar

- **[Fato]** A [documentação do Docker](https://docs.docker.com/engine/network/drivers/host/) diz que a rede do host no Docker Desktop funciona na camada 4 e não suporta protocolos abaixo de TCP/UDP. ARP está abaixo.
- **[Fato]** O Homelable [documentou](https://github.com/Pouzor/homelable/pull/398) o efeito: sem MAC, um aparelho que muda de IP reaparece como novo. Em Docker Desktop, segundo eles, não tem conserto.
- **[Fato]** Um usuário do WatchYourLAN no WSL2 [só via a sub-rede do WSL](https://github.com/aceberg/WatchYourLAN/issues/20).
- **[Fato]** A [Microsoft](https://learn.microsoft.com/en-us/windows/win32/api/iphlpapi/nf-iphlpapi-sendarp) confirma que `SendARP` envia a consulta ARP quando o endereço não está na tabela, e que só alcança a mesma sub-rede.
- **[Inferência]** Um processo nativo no Windows é o único caminho simples neste PC.

## 6. IA dentro do app: como fizeram e os riscos

| Projeto | O que a IA faz | O que sai da casa |
|---|---|---|
| mstras/lanlens | Marca, modelo, sistema, confiança e justificativa. Com provedor configurado, roda **sozinha** em aparelho novo; abaixo de 0,5 de confiança, mostra mas não aplica | [Autor diz] só o prefixo do MAC, nomes, dados mDNS/UPnP e textos das portas. Com Ollama fica local |
| MyNeS | Botão por aparelho; pesquisa na web e cita fontes | [Fato, li o código](https://github.com/fxerkan/my_network_scanner/blob/main/mynes/analysis/ai_identify.py) **IP, MAC completo, nome**, portas e textos de serviços |
| bastion | Responde perguntas sobre uma foto da rede | [Instruções no código](https://github.com/0xCodez/bastion/blob/main/agents/prompt.js): remove MAC completo, nomes, nome do Wi-Fi e parte do IP público. "Lev's-iPhone" vira "iphone" |
| egressview | Análise do tráfego | IP, nome, MAC e destinos; [exige consentimento](https://github.com/yo1t/egressview/blob/main/docs/setup-ai-insights.md) para nuvem; Ollama local |
| edgemcp | O Claude consulta a rede pelo MCP | O servidor não envia nada; o que o Claude lê vai para a Anthropic |

**Riscos**
1. **Privacidade.** Nomes como "iPhone-da-Maria" identificam pessoas; MAC completo identifica o aparelho. Enviar só prefixo do MAC, tipo de serviço e portas.
2. **Erro com confiança.** O texto de instruções do MyNeS alerta que modelos fracos inventam modelos de câmera a partir de portas. Exigir confiança, motivo e opção "não sei".
3. **Aparelho malicioso escrevendo para a IA.** O nome de um aparelho é texto de terceiros. O bastion manda tratar esses textos só como dados.
4. **A IA não deve bloquear nada nem decidir que é intruso.** Ela explica; a pessoa decide.

**Sugestão [Inferência]:** botão "O que é isso?" por aparelho, mostrando exatamente o que será enviado. O app funciona inteiro sem IA. Dá para usar o Claude Code já instalado, como faz o bastion, em vez de chave paga; confirmar as regras de uso antes.

## 7. Reaproveitar ou construir?

**Recomendação: construir, reaproveitando ideias e trechos MIT.**

| Opção | A favor | Contra |
|---|---|---|
| Usar o lanlens (mstras) pronto | Pronto, bonito, nativo, MIT | Em inglês, um autor, dias de vida, atualiza-se sozinho |
| Adaptar o lanlens | Economiza a parte difícil | Muita coisa inútil aqui (vários locais, contas, Home Assistant); herdar código não testado |
| NetAlertX | Maduro | Pede Linux 24 h; visual de administrador |
| **Construir pequeno** | Português, visual próprio, código que o Claude Code consegue manter | Exige cuidado com falsos alarmes |

Licenças: MIT permite copiar mantendo o aviso de autoria. GPL/AGPL (NetAlertX, netscan, Scanopy) impõem obrigações a quem distribui o programa. Sem licença (netwatch-windows, W4N7ED): não copiar.

**De onde tirar cada ideia**
- Mapa em anéis com o roteador no centro: lanlens (mstras).
- Planta da casa com cômodos: MyNeS.
- Varredura no Windows: lanlens e a tabela do netwatch-windows.
- "Acho que é uma TV, confiança média, porque…": wifi-scanner.
- Botões "É meu" e "Não é meu": netwatch-windows.
- Modo de demonstração com rede falsa, para aprovar o visual antes: lanlens (`LANLENS_SIMULATE`).

**Primeira versão [Inferência]:** serviço local + página em `127.0.0.1`; `SendARP` + mDNS + UPnP + NetBIOS + base de fabricantes offline; SQLite fora do OneDrive; mapa animado, ficha do aparelho com nome, dono e cômodo; alerta de novo. Deixar para depois: IA, tráfego, vulnerabilidades, celular.

### Erros a evitar
1. **Alarme no primeiro dia.** Fazer um cadastro inicial ("são todos seus?") e só depois alertar.
2. **MAC aleatório = falso intruso.** O 2º caractere 2, 6, A ou E indica [endereço aleatório](https://github.com/netalertx/NetAlertX/blob/main/docs/RANDOM_MAC.md). Sugerir "pode ser o celular X"; ideia ainda [em aberto no NetAlertX](https://github.com/netalertx/NetAlertX/issues/1864).
3. **Celular dormindo = "saiu de casa".** iPhones ignoram ARP frequente, [segundo o NetAlertX](https://github.com/netalertx/NetAlertX/blob/main/docs/FIX_OFFLINE_DETECTION.md). Exigir várias falhas seguidas e combinar ARP com ping.
4. **Identificar pelo IP.** O IP muda; usar MAC mais outros sinais.
5. **"Varredura falhou" mostrado como "rede vazia".** O MyNeS chama isso de o pior erro possível de um scanner.
6. **Achar que local é seguro.** Escutar só em `127.0.0.1`, conferir `Host` e `Origin`, proteger alterações.
7. **Exibir nome de aparelho sem tratar.** No NetAlertX, um [aparelho da rede podia executar código no painel](https://github.com/netalertx/NetAlertX/security/advisories/GHSA-5c59-vw53-x889). O projeto tem ainda [outras falhas críticas publicadas](https://github.com/netalertx/NetAlertX/security/advisories).
8. **Antivírus.** O Scanopy foi [marcado como trojan](https://github.com/scanopy/scanopy/issues/434) em uma versão que passou a usar `SendARP`; o autor suspeitou dessa mudança, sem confirmação no tópico. Executável sem assinatura também aciona o SmartScreen. Rodar pelo código-fonte pode reduzir o atrito [Inferência].
9. **Pegar a placa errada.** Ignorar VPN, WSL e Hyper-V.
10. **Confiar só nos testes da IA.** O netscan passava nos testes com o "offline" quebrado. Conferir desligando o Wi-Fi de um celular.
11. **Crescer sem parar.** Um recurso por vez.
12. **Prometer demais.** O PC só vigia quando ligado; não vê redes de convidados isoladas nem os sites que os outros aparelhos acessam. "Novo" não é "intruso".

O fórum [Level1Techs](https://forum.level1techs.com/t/how-much-do-you-trust-vibe-coded-software-on-your-home-network/258920) discute a confiança nesses programas: menor privilégio, senhas longe dos agentes e desconfiança de testes escritos pela própria IA.

## 8. Limites desta pesquisa
- **Reddit:** nenhuma discussão relevante apareceu nas buscas; não abri o site diretamente. Pode haver.
- **Hacker News:** duas buscas específicas deram zero. O [Atlas](https://news.ycombinator.com/item?id=45260827) foi publicado lá, com 2 pontos, sem menção a IA.
- **YouTube:** nenhum vídeo específico encontrado.
- **Brasil:** nenhum projeto brasileiro equivalente encontrado.
- Quase todos os projetos com IA têm pouquíssimas estrelas; ninguém independente validou a qualidade.
- Não testei nenhum programa. Desempenho e facilidade são o que os autores declaram.
