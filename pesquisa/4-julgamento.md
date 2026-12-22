# 4. Julgamento: o que construir

21/12/2026. Li os três relatórios por inteiro e conferi na rede e no PC, só com leitura, o que mudava a decisão. O que está marcado **[conferi]** eu mesmo medi ou li hoje.

## 1. Veredito

Construir do zero um app pequeno para Windows, em C#, no mesmo molde do seu Rastreio de Encomendas: ícone perto do relógio e uma tela visual feita como página web.
Não usar pronto: os pagos bons exigem assinatura ou equipamento. O lanlens é bonito, mas tem 20 dias, está em inglês e traz muita coisa que você não pediu.
Do lanlens (licença MIT) aproveitamos só ideias.
O coração do app não é o mapa. É **você dar nome a cada aparelho uma vez e o app avisar, sem exagero, quando aparecer um que você não confirmou**.
Ele nunca vai afirmar "intruso", porque nenhum dado disponível prova isso.

## 2. Primeira versão, em ordem

**0. Imagem da tela para aprovar, antes do código.**
Motivo: o pedido é visual, e mudar uma imagem custa pouco.
Pronto quando: você disser "Aprovo" para uma prévia com 25 aparelhos, em três situações: tudo certo, aparelho novo e verificação falhou.

**1. Varredura que não perde ninguém.**
Motivo: hoje um aparelho real escapou do relatório 3 (seção 9). Presente = respondeu a ARP **ou** ping, sempre com o MAC lido em seguida.
Pronto quando: em 10 ciclos seguidos aparecem o roteador, os 4 Decos, as 2 impressoras, as 2 TVs, o Google TV e o Fire TV. O .111 e o .131, que ignoram ping, também aparecem. O Wi-Fi deste PC (.144) **não** aparece como outro aparelho.

**2. Ficha do aparelho: nome, tipo, dono, cômodo.**
Motivo: é o que responde "qual aparelho é qual". O app já sugere nome e tipo, com o motivo ("a própria TV informou o modelo").
Pronto quando: você renomeia a Bravia, reinicia o PC e o nome continua. Se ela mudar de IP, continua a mesma ficha.

**3. Tela principal** (seção 3).
Pronto quando: sem ajuda, você diz em 5 segundos se está tudo certo e acha a impressora Epson.

**4. Botão "Descobrir qual é".**
Motivo: há 5 aparelhos sem dono conhecido e adivinhar não resolve. O app acompanha um só, a cada 3 segundos, enquanto você desliga o Wi-Fi ou tira da tomada o aparelho suspeito.
Pronto quando: com o S26, o app mostra "sumiu" em até 45 segundos após desligar o Wi-Fi e "voltou" depois de religar. Então os 5 desconhecidos podem ser resolvidos assim.

**5. Aviso de aparelho novo** (seção 4).
Pronto quando: terminado o censo, um celular que nunca entrou na rede gera **um** aviso em até 2 minutos. Sair e voltar com ele não gera outro.

**6. Presença honesta e histórico simples.**
Motivo: dá vida à tela e mostra quando algo chegou.
Pronto quando: o S26 fica uma noite com a tela apagada sem gerar aviso nem "saiu de casa". Uma TV tirada da tomada fica apagada em até 10 minutos.

**7. "Verificação falhou" nunca vira "rede vazia".**
Pronto quando: sem o cabo de rede, a tela fica cinza com "Não consegui verificar", mantém o último retrato com a hora e não registra saída de ninguém.

Nada além disso entra na primeira versão.

## 3. Tela principal

### Disposição
```
┌──────────────────────────────────────────────────────────────┐
│ ●  Tudo certo. 20 aparelhos conectados, todos confirmados.   │
│    Verificado há 40 s                         [Verificar]    │
├──────────────────────────────────────────────────────────────┤
│ PRECISA DE VOCÊ (só existe quando há algo)                   │
│ [celular?] Entrou às 20h14   [É meu][É visita][Não conheço]  │
├──────────────────────────────────────────────────────────────┤
│   CELULARES E PCs            TV E SOM                        │
│   ▣ ▣ ▣ ▣                    ▣ ▣ ▣ ▣ ▣ ▣                     │
│                  ( ROTEADOR )                                │
│                  4 Decos ▪▪▪▪                                │
│   CASA INTELIGENTE           IMPRESSORAS                     │
│   ▣ ▣ ▣                      ▣ ▣                             │
├──────────────────────────────────────────────────────────────┤
│ HOJE   20h14 TV da sala ligou · 19h50 Notebook chegou · …    │
└──────────────────────────────────────────────────────────────┘
```

- **Topo:** uma frase grande e uma cor. É a resposta à pergunta principal.
- **Meio:** roteador no centro, com um pulso curto a cada verificação. Em volta, "ilhas" por tipo.
- **Aparelho:** desenho grande do tipo (TV, celular, impressora, lâmpada), nome embaixo e cômodo em letra menor. IP e MAC não aparecem aqui.
- **Rodapé:** uma linha com os últimos acontecimentos, em frases.

### Por que ilhas, e não anéis nem planta da casa
O relatório 2 prefere anéis; o 1 prefere cômodos. Com 25 nomes, os anéis embolam o texto. A planta exige que você arrume tudo antes de ver algo útil. As ilhas funcionam já no primeiro minuto, porque o tipo é quase sempre reconhecido.

### Cores e estados
Cada estado tem também símbolo ou texto; nunca só cor.

| Estado | Aparência |
|---|---|
| Confirmado, conectado | colorido, ponto verde |
| Confirmado, sem resposta | desenho apagado, "visto às 18h20" |
| Visita | contorno azul, etiqueta "visita" |
| Não confirmado | contorno laranja, "?" |
| Não reconhecido por você | contorno vermelho, "!" |
| Este PC | etiqueta "você está aqui" |

**Frase do topo**, na ordem em que cada caso vence:
1. Cinza: "Não consegui verificar a rede. Último retrato: 20h10."
2. Cinza: "Você não está na rede de casa. Vigilância pausada."
3. Vermelho: "Um aparelho que você não reconheceu está conectado."
4. Laranja: "2 aparelhos esperam sua confirmação."
5. Verde: "Tudo certo. N aparelhos conectados, todos confirmados."

"Tudo certo" fala só dos aparelhos. O app não deve dizer "rede segura".

### Ao clicar
Abre um painel à direita, sem trocar de tela:
- desenho, nome editável, tipo, dono e cômodo;
- "Acho que é: Echo, da Amazon. Certeza média, porque o fabricante é Amazon e ele aceita Spotify";
- primeira vez visto, última vez visto e os horários de hoje;
- botões *Descobrir qual é*, *É o mesmo que…* e *Não conheço*;
- "Detalhes técnicos", fechado, com IP, MAC e fabricante.

Clicar no roteador mostra os 5 equipamentos de rede.

### Com os 25 de hoje
- 5 são equipamentos de rede e ficam juntos no centro. Não entram na contagem do topo.
- Sobram 20: 4 celulares e PCs reconhecidos (este PC, os 2 notebooks e o S26), 6 de TV e som, 3 de casa inteligente, 2 impressoras e 5 em "Precisa de você".
- Até 8 por ilha, tamanho normal. Acima disso, os desenhos diminuem. A partir de 13, "ver mais 5".
- Em "Precisa de você" aparecem até 3 cartões e "mais 2".
- Aparelho sem resposta há 7 dias sai da tela e vai para "Ausentes". Não é apagado.

### Sem fingir dados
- **Deco de cada aparelho:** não sabemos. Os Decos ficam juntos no centro, **sem linhas** até os aparelhos. Na ficha: "Em qual Deco está: ainda não disponível."
- **Cabo ou Wi-Fi, sinal, consumo, sites:** não aparecem. Nada de barrinhas de sinal ou gráfico decorativo.
- **"Saiu de casa":** o app não sabe. Escreve "sem resposta desde 18h20".
- **Hora de chegada:** é a hora em que o app viu. Se o PC estava desligado: "já estava conectado quando comecei a vigiar, às 10h42".

## 4. Regra de aparelho novo

### Identidade
- Cada ficha tem um código próprio e uma **lista de MACs**. MAC conhecido = a mesma ficha, com qualquer IP.
- MAC nunca visto = ficha nova, "não confirmado". Nunca se junta sozinha a outra.
- MAC aleatório: o segundo caractere é 2, 6, A ou E. Serve só para mudar o texto; não aumenta nem diminui a suspeita.
- O app **sugere** "pode ser o mesmo que X" somente se:
  1. número de série ou identificador UPnP é igual, ou o nome anunciado é igual e não genérico; e
  2. X não respondeu em nenhum momento desde que o novo apareceu.
  Você decide. Ao aceitar, o MAC novo entra na lista da ficha X.
- Nomes como "Android_…", "Android-4", "linux-7" e "SpotifyConnect" são genéricos e não contam.
- Os MACs das placas deste PC formam uma única ficha, "Este PC".
- Placa usada: a que tem a rota para o roteador, com IP 192.168.x. Ignorar Tailscale, Wintun, Bluetooth e Hyper-V.

### Ciclo
- A cada 60 s: ARP e ping em toda a faixa. MAC de quem só respondeu ao ping: segunda consulta e tabela de vizinhos.
- Se nem assim houver MAC, contar como "resposta sem identificação" nos detalhes. Não criar ficha pelo IP. Se o mesmo IP repetir por 3 ciclos, mostrar "Há um aparelho que ainda não consegui identificar".
- mDNS, UPnP e NetBIOS: a cada 10 min e logo que surge um MAC novo. Portas conhecidas: só no MAC novo, uma vez.
- **Ciclo inválido:** o roteador não respondeu, ou o PC acordou há menos de 60 s. Não altera a presença de ninguém.
- **Fora de casa:** o MAC do roteador não é o gravado. Não varrer. Perguntar uma vez: "Você trocou de roteador?"

### Censo dos primeiros dois dias
1. A primeira varredura coloca todos como "não confirmado". **Nenhum aviso do Windows.**
2. Os que têm identificação forte vêm com nome e tipo sugeridos e um botão "Confirmar os N reconhecidos". A lista fica visível e você pode desmarcar.
3. Durante 48 horas de vigilância efetiva, os que surgirem entram em "Precisa de você", em silêncio. No máximo um resumo por dia.
4. Você pode encerrar antes. Ao fim, quem não foi confirmado **continua laranja**. O censo nunca aprova ninguém sozinho.

### Depois do censo
- MAC novo: grava na hora, tenta identificar por até 30 s e emite **um** aviso.
- 3 ou mais novos em 10 minutos: um único aviso-resumo.
- Sem resposta sua: o cartão fica. O aviso não se repete.
- *É meu*: confirmado. *É visita*: vale 7 dias desde a última vez visto; depois, se voltar, pergunta de novo.
- *Não conheço*: vermelho. Avisa a cada retorno após pelo menos 1 hora ausente, no máximo uma vez por dia.

### Celular que dorme
- 1 a 4 ciclos sem resposta: nada muda. Hoje um aparelho falhou no ARP e respondeu ao ping no mesmo minuto [conferi].
- **Aparelho fixo** (TV, impressora, Deco, tomada): apaga após 5 ciclos válidos.
- **Celular, notebook ou tipo desconhecido:** apaga após 30 minutos.
- Voltar a responder nunca gera aviso para um aparelho confirmado.
- Os 5 ciclos e os 30 minutos são **ponto de partida**. Ajustar depois da primeira noite de medição.

### Textos exatos
| Situação | Título | Texto |
|---|---|---|
| Fabricante conhecido | Aparelho novo na rede | Entrou um aparelho da {fabricante} às {hora}. É seu? |
| MAC aleatório | Aparelho novo na rede | Entrou um aparelho com endereço privado às {hora}. É comum em celulares. É de alguém da casa? |
| Sem identificação | Aparelho novo na rede | Entrou um aparelho às {hora} e não consegui descobrir o que é. Quer ver? |
| Parece conhecido | Pode ser um aparelho seu | O que entrou às {hora} se apresenta como "{nome}". É o mesmo? |
| Vários | {n} aparelhos novos na rede | Entraram nos últimos 10 minutos. Clique para conferir. |
| Voltou um não reconhecido | Aparelho não reconhecido voltou | O aparelho que você marcou como "Não conheço" entrou às {hora}. |
| Já estava quando o PC ligou | Aparelho novo na rede | Já estava conectado quando comecei a vigiar, às {hora}. É de alguém da casa? |

**Após "Não conheço":** "Isso não prova que seja um intruso. Antes, confira TVs, tomadas e celulares da família. Se continuar sem dono, troque a senha do Wi-Fi no aplicativo Deco. Isso desconecta todos os aparelhos do Wi-Fi, e você terá de reconectar os seus."

## 5. Arquitetura mínima

| Item | Decisão | Por quê |
|---|---|---|
| Linguagem | C# / .NET 10, um `.exe` | O SDK 10.0.405 está instalado [conferi]. Já há dois apps nesse molde |
| Tela | HTML dentro de janela WebView2 | Visual de site, janela de app. O Rastreio já usa WebView2 |
| Processo | Um só, na bandeja; a janela abre e fecha sem parar a vigilância | Sem serviço do Windows e sem Docker |
| Varredura | SendARP e IcmpSendEcho do Windows; mDNS, UPnP e NetBIOS próprios | O `scan.py` já prova o método; é portar, corrigindo a união ARP + ping |
| Dados | `%APPDATA%\MinhaRede\`: `aparelhos.json` e `eventos-AAAA-MM.jsonl`, 90 dias | Fora do OneDrive. Para 25 aparelhos, banco de dados é excesso |
| Gravação | Arquivo temporário e troca, com uma cópia anterior | Este PC teve pelo menos 3 desligamentos bruscos desde 14/12 [conferi] |
| Início | Chave `Run` do usuário, com `--bandeja` | É como o Rastreio inicia [conferi] |
| Fabricantes | Lista oficial da IEEE embutida | Exige um download na construção: pedir sua autorização |

Python funcionaria, mas o C# reaproveita bandeja, avisos, início automático e Telegram que você já usa.

### Segurança da página
- **Não abrir porta nenhuma.** A tela conversa com o programa pelas mensagens internas do WebView2. Isso elimina o caso em que um site aberto no navegador comanda o app, falha real do netscan citada no relatório 2.
- Consequência: não abre no Chrome nem no celular nesta versão. É uma troca consciente.
- Nome vindo de aparelho entra sempre como texto, nunca como HTML. Página sem conteúdo externo e com política de conteúdo restrita.
- Descrição UPnP: buscar só no próprio IP que respondeu, dentro da rede local, sem redirecionamento, com limite de tamanho e sem DTD.
- O app não tem função de bloquear, não pede senha e não envia nada para fora.

## 6. Fase 2, em ordem

1. **Aviso no Telegram.** Já existe no Rastreio e serve quando você não está no PC. O texto sai da casa: só com sua escolha e sem MAC, IP ou nome.
2. **Em qual Deco cada aparelho está.** Um teste único, com você digitando a senha. Só vira função se o teste passar.
3. **Foto própria do aparelho e visão por cômodo.** Ficam bons depois que os nomes existirem.
4. **Máquina do tempo.** Faz sentido após semanas de histórico.
5. **Ver no celular.** Só com porta protegida ou pelo Tailscale; exige rever a segurança.

### Fora de vez
| O que | Motivo |
|---|---|
| Bloquear por ARP spoofing | Derruba conexões, é técnica de ataque e falha |
| Sites acessados por cada pessoa | Exige equipamento sempre ligado e é vigilância da família |
| Omada, SNMP, espelhar porta, Npcap | Muito risco ou trabalho, pouco ganho para o pedido |
| API do Fing | Exige conta e outro programa para algo que o PC já faz |
| IA identificando sozinha | Envia dados e erra com confiança; "Descobrir qual é" resolve melhor |
| Nota de segurança e caça a vulnerabilidades | Vira painel técnico e falsa certeza |
| Teste de velocidade, tráfego, mapa-múndi | Bonito, mas não responde a quem está na rede |

## 7. Riscos e o que não foi provado

1. **Tempo de ausência.** Só há cerca de 20 minutos de medições, de dia. Nenhuma noite, nenhum iPhone dormindo confirmado.
2. **Vigia só com o PC ligado e em casa.** É um notebook. Está configurado para não suspender e costuma ficar dias ligado, mas pode sair de casa ou travar.
3. **MAC copiado passa despercebido.** O app ajuda; não é tranca. A senha do Wi-Fi é a proteção real.
4. **Rede de convidados** isolada pode não aparecer.
5. **Decos:** modelo desconhecido e leitura não testada na sua casa.
6. **Antivírus** pode estranhar um programa que varre a rede. Só o teste do `.exe` dirá.
7. **Varredura a cada 60 s:** não foi medido se incomoda aparelhos a bateria. Se incomodar, passar a 2 minutos.

### Achado fora do pedido, mas importante
**O firewall do Windows está desligado nos três perfis e o UAC (aviso de administrador) também** [conferi]. O Windows não registra outro firewall instalado. Há programas aceitando conexões da rede, como RemoteMouse e o compartilhamento de arquivos. Se um estranho entrar no Wi-Fi, este PC fica mais exposto. Pode ter sido escolha sua: não mudei nada. Vale decidir com calma, porque religar pode afetar RemoteMouse, qBittorrent e a recepção de nomes pelo novo app. Com o UAC desligado, o app também rodará com poder de administrador, mais um motivo para não abrir porta.

## 8. Perguntas para o dono

1. **Aceita começar com um app de janela no PC, sem abrir no celular?** Padrão: sim. É mais simples e mais seguro.
2. **Quer avisos no celular, pelo Telegram, na fase 2?** Padrão: sim, só para aparelho novo ou não reconhecido, sem identificação no texto.
3. **Topa, depois da primeira versão pronta, testar a leitura dos Decos digitando sua senha?** Padrão: sim, uma vez, sem guardar a senha. Pode desconectar o aplicativo Deco do celular por alguns instantes.

Reconhecer os 5 aparelhos não precisa de resposta agora: o próprio app conduz isso.

## 9. Erros e afirmações fracas nos relatórios

### Relatório 3 (a rede)
- **Faltou um aparelho.** O .127, MAC aleatório, respondeu ao ping na primeira rodada e está nos dados brutos, mas o coletor só registrava quem respondia ao ARP. Reapareceu hoje às 13h32 e li seu MAC [conferi]. São **25 aparelhos, 5 com MAC aleatório e 5 não identificados**, e não 24, 4 e 4.
- Por isso, "ARP é a mais completa" leva a erro se usada sozinha. No mesmo teste, o .123 falhou no ARP e respondeu ao ping.
- **"Não encontrei confirmação" de Deco em modo ponto de acesso.** Existe: no [relato 691](https://github.com/amosyuen/ha-tplink-deco/issues/691) do próprio projeto citado, dois Deco BE95 nesse modo devolvem os clientes de cada unidade. É outro modelo e um só relato: anima, não prova.
- O .145 é Android com mais certeza do que o "média" indicado: o serviço que ele anuncia é o do Quick Share do Google [conferi o código].
- "O S26 seria reconhecido pelo nome mesmo com outro MAC" é frágil: esse nome vem da depuração sem fio e some quando ela é desligada.
- Não citou o .NET 10 nem o WebView2, decisivos para a arquitetura, nem o firewall desligado.
- A dúvida sobre funcionar sem administrador pouco importa neste PC, porque o UAC está desligado. Continua sem teste para outro PC.

Pista para os 5: as anotações de projetos anteriores citam um **iPhone 17 Pro Max** e um **Note 20 Ultra**, e nenhum aparece identificado. O Note 20 já usou o IP .132, mas IP muda e isso não prova nada. São os primeiros a testar.

### Relatório 2 (projetos com IA)
- "O lanlens atualiza-se sozinho" está exagerado: segundo o README, ele procura versões sozinho, mas a instalação depende de clicar em "Update now".
- "Quase exatamente o que se quer" é generoso: está em inglês, com vários locais, contas e testes de rede. Confirmei licença MIT, 0 estrelas e último envio em 03/12.
- SQLite e servidor em `127.0.0.1` foram dados como naturais. Para este caso, nenhum dos dois é necessário.

### Relatório 1 (apps pagos)
- "Falta um mapa bonito" vale só para os produtos pagos vistos, e quase tudo veio de imagens promocionais. Não é prova de que mapa seja o mais importante.
- Coloca o mapa em 1º e a triagem em 2º. Inverti: sem nomes confirmados, o mapa é só enfeite.
- Boa parte está marcada "via busca". Não afeta a decisão, porque nada será comprado.
