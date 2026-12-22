# Apps pagos de rede doméstica: o que fazem, o que copiar

Pesquisa feita em 21/12/2026. Só leitura: nada foi instalado, nenhuma conta criada, nenhum app testado.

**Como ler as marcas**
- **[C]** confirmado: li a página da fonte (ou vi a imagem) hoje.
- **[B]** via busca: veio do resumo do buscador sobre a página citada; não abri a página (ex.: help.fing.com e help.firewalla.com recusam leitura automática). Confiável, mas confira antes de depender.
- **[I]** inferência minha.

Preços em dólar são dos EUA, sem impostos, salvo indicação.

---

## 0. Conclusões que mudam o projeto

1. **Ninguém do segmento doméstico só-software mostra um mapa bonito da casa.** O Fing, líder, usa cartões e listas [C, imagem oficial]. O melhor mapa visto é o do UniFi, que exige equipamento próprio. Esse é o espaço livre para o nosso app. [I, limitado aos produtos vistos]
2. **O MAC aleatório é a maior fonte de falso intruso em todos eles**, e nenhuma documentação lida descreve uma solução automática: mandam desligar ou fixar o endereço no aparelho.
3. **Um PC comum lista quem está conectado, mas não vê o tráfego dos outros aparelhos.** Quem mostra "o que cada um está fazendo" é o roteador ou uma caixa no caminho. O app não deve prometer isso. [I, técnica]
4. **O Fing Desktop oferece uma API local gratuita** com a lista de aparelhos (tipo, fabricante, IP, MAC, ligado/desligado). Pode servir de fonte de dados opcional para o nosso site visual. Exige conta no Fing. [C/B]

---

## 1. Produto a produto

### Fing (o concorrente mais direto; roda no PC)

**Preço**

| Plano | EUA, site oficial [C] | Brasil, App Store [C] |
|---|---|---|
| Grátis | US$ 0; até 3 varreduras manuais por dia; linha do tempo só de hoje | grátis |
| Starter / Iniciante | não aparece mais na página de preços; ainda na App Store por US$ 3,99/mês | R$ 14,90/mês ou R$ 129,90/ano |
| Premium | US$ 7,99/mês ou US$ 79,99/ano (App Store EUA: US$ 69,99/ano) | R$ 34,90/mês ou R$ 299,90/ano |
| Professional | US$ 16,99/mês ou US$ 169,99/ano | não listado |

Fontes: https://www.fing.com/pricing/ · https://apps.apple.com/br/app/fing-network-scanner/id430921107 · https://apps.apple.com/us/app/fing-network-scanner/id430921107

**O que faz:** varredura, identificação de aparelhos, presença de pessoas, alertas por celular e e-mail, bloqueio, teste de velocidade, portas abertas. Monitoramento contínuo exige Fing Desktop, Fing Agent ou Fingbox ligado [C, preços]. A Fingbox não é mais vendida [C, https://www.fing.com/news/fing-cloud-api-mcp/].

**Visual** [C, imagem oficial de março/2026: https://www.fing.com/wp-content/uploads/2026/03/Fing_Desktop-Hero_mobile_V1.webp]
- Home com seis cartões: aparelhos online (barra verde/cinza e "10 found, 0 unrecognized"), pessoas online (círculos com inicial), eventos de hoje, velocidade, configuração da rede e segurança (barra de "Insecure" a "Secure").
- Cada cartão tem uma frase-resumo e um link para o detalhe.
- Não encontrei mapa ou topologia.

**API local:** `GET /devices` e pessoas, porta 49090, com chave. Descrita como gratuita [C: artigo acima; B: https://www.fing.com/integrations/local-api/]. Há relato antigo (2020) de que exigia plano pago; confirmar na prática.

### GlassWire (vê o próprio PC, não a casa)

- **Preço** [C]: grátis (histórico de 24 h) ou Premium US$ 2,99/mês pago anualmente. https://www.glasswire.com/pricing/
- **O que faz:** tráfego por programa do Windows, firewall, lista de aparelhos da rede. Alerta de aparelho novo é Premium.
- **Visual** [C, imagens oficiais]: o mais bonito em dados. Ondas coloridas sobrepostas (amarelo desce, rosa sobe), medidor em arco, mapa-múndi com linhas ao vivo e um controle deslizante de tempo embaixo ("Time Machine"). https://www.glasswire.com/features/
- Também avisa sobre "evil twin", rede falsa com o mesmo nome da sua.

### Firewalla (caixa física no caminho)

- **Preço** (sem assinatura) [B]: Purple SE US$ 289; Gold SE cerca de US$ 499 a 549; Orange com Wi-Fi 7 US$ 429 de tabela. A loja oficial recusou leitura (erro 429), então confirme. Fontes: https://firewalla.com/purplese · https://tech-insider.org/firewalla-purple-se-vs-gold-se-vs-gold-pro-2026/ · https://the-gadgeteer.com/2026/01/23/firewalla-orange-brings-wi-fi-7-and-zero-trust-to-a-portable-firewall/ . A "sem assinatura" está confirmada na análise da PCWorld [C].
- **Visual** [C, PCWorld]: home com desempenho e tráfego de 24 h, atalhos de bloqueio e aparelhos fixados. Alarmes em linguagem de gente: "watching video", "playing games". https://www.pcworld.com/article/2166704/firewalla-gold-se-review-superb-network-protection-no-subscription-required.html

### UniFi / Ubiquiti (equipamento próprio; melhor referência de mapa)

- **Preço** [B]: programa sem mensalidade [I]; Express 7 US$ 199 e Dream Router 7 US$ 279, antes da sobretaxa. https://store.ui.com/us/en/category/cloud-gateways-wifi-integrated
- **Visual** [C, vídeo oficial, 12/10/2026]: topologia em árvore com **fotos dos produtos** (HomePod, MacBook, TV LG), nome e força do sinal abaixo, linhas tracejadas e uma **linha do tempo vertical com ícones de eventos** ao lado. https://blog.ui.com/article/introducing-unifi-network-11
- **Time Machine Topology** [C]: volta até 24 h e mostra quem entrou e saiu. Fluxos ao vivo atualizam a cada 10 a 60 s. A análise era da versão candidata, atualizada em 20/10/2026. https://lazyadmin.nl/home-network/unifi-network-11-heres-what-actually-changed/
- **Topology Spotlight** (10.6) [B]: esconde o que não interessa ao grupo selecionado. https://blog.ui.com/article/introducing-unifi-network-10-6
- **WiFiman** [B]: app grátis da mesma empresa; a varredura completa é no celular, e a versão para PC é limitada. https://help.ui.com/hc/en-us/articles/205204150

### Domotz (profissional)

- **Preço** [C]: € 35 por local/mês; residencial via integrador € 20 por casa/mês, até € 8 em volume. Teste de 14 dias. https://www.domotz.com/pricing.php
- **O que faz:** descoberta, alertas e mapa de topologia automático. O alerta diz em que ponto de acesso ou porta do switch o aparelho entrou [B]. https://www.domotz.com/features/new-device-event.php
- Caro e técnico para casa. Serve como lição sobre mapas que ficam ilegíveis (seção 4).

### Eero, Google Home/Nest e TP-Link Deco (roteadores mesh)

| | Preço extra | Destaque | Visual |
|---|---|---|---|
| **Eero** | Plus US$ 9,99/mês ou 99,99/ano [B, terceiros: https://subger.com/en/service/eero-secure] | Perfil "Unassigned" recebe todo desconhecido [C] | Lista de recentes na Home; símbolo por tipo; fluxo de eventos com horário nos planos pagos |
| **Google** | Alerta incluso no app [I: a página não cita cobrança] | Aviso de aparelho novo; ações: pausar, rede de convidados, trocar senha [C] | Lista e cartões [I] |
| **Deco** | HomeShield: Security+ US$ 4,99/mês ou 35,99/ano; controle dos pais US$ 2,99/mês ou 17,99/ano [C] | Avisos de entrada e saída [B] | Lista de clientes com nome editável [B] |

Fontes: https://eero.com/support/hc/en-us/articles/38272218181403-What-is-Unassigned-Device-Control · https://eero.com/support/hc/en-us/articles/24967603269659-What-are-eero-Events · https://support.google.com/googlenest/answer/10116602 · https://www.tp-link.com/us/support/faq/4319/ · https://www.tp-link.com/us/support/faq/1458/

### Outros

- **SoftPerfect WiFi Guard** (Windows): US$ 15 por um PC, licença perpétua da versão [B]; teste sem prazo, limitado a 20 aparelhos [C]. Varre em intervalos e alerta desconhecidos. É o mais parecido com o nosso "núcleo" técnico, sem apelo visual. [I] https://www.softperfect.com/order/?product=wfg · https://www.softperfect.com/products/wifiguard/
- **Bitdefender Home Scanner:** encerrado em 31/08/2023 [B]. https://www.bitdefender.com/consumer/support/answer/19606/
- **Bitdefender BOX:** versão 1 encerrada em 2021; situação da BOX 2 contraditória entre fontes [B].
- **NETGEAR Armor** (Bitdefender dentro do roteador): US$ 99,99/ano, data da página incerta [B]. https://www.netgear.com/home/services/armor/
- **NetSpot:** mapa de calor do sinal Wi-Fi, não monitor de aparelhos; não achei preço oficial atual (fontes de terceiros divergem de US$ 119 a 149 para o Pro) [B]. Serve só como inspiração visual.
- **Gratuitos simples:** Advanced IP Scanner, Angry IP Scanner, Wireless Network Watcher. Resolvem em lista ou tabela, o oposto do pedido [C]. https://alternativeto.net/software/fing/?platform=windows

---

## 2. Como identificam os aparelhos

**Técnicas**
- **Fabricante pelo MAC**: o começo do endereço indica quem fez a placa. O eero avisa que esse é o fabricante do *chip*, nem sempre a marca que você conhece [B].
- **O que o aparelho anuncia na rede**: a Lansweeper, que usa a tecnologia do Fing, cita mais de 15 protocolos, entre eles DHCP, UPnP, Bonjour, NetBIOS e SNMP [B]. https://www.lansweeper.com/partners/technology-partners/embed/device-recognition/
- **Catálogo e nota de confiança**: o Fing cruza com um catálogo próprio, dá nota de 0 a 100 e usa correções dos usuários [B].
- **Pergunta ao usuário**: "Reconhecemos certo? Sim/Não", com opção de corrigir [C]. https://www.fing.com/?p=1359

**O que o usuário pode editar**

| | Nome | Ícone | Foto | Dono | Local | Outros |
|---|---|---|---|---|---|---|
| Fing | sim | sim, de uma lista | não encontrado | sim | sim | notas, "importante", tempo para considerar offline |
| UniFi 11 | sim | sim | **sim, câmera ou arquivo** | não encontrado | não encontrado | alertas por aparelho crítico |
| Eero | sim | sim | não encontrado | via perfil | não encontrado | pausar perfil |
| Firewalla | sim | não confirmado | não encontrado | sim ("Users") | não encontrado | grupos |
| Deco | sim | não confirmado | não encontrado | via controle dos pais [I] | não encontrado | |

Fontes adicionais [B]: https://help.fing.com/hc/en-us/articles/26496527350300 · https://help.fing.com/hc/en-us/articles/26645161296796-Assign-and-Manage-Users · https://eero.com/support/articles/how-do-i-identify-the-devices-on-my-network-and-assign-nicknames · https://help.firewalla.com/hc/en-us/articles/22912094066707

---

## 3. Intruso, aparelho novo e MAC aleatório

**Como detectam:** em geral, "MAC que nunca vi = novo". Nenhum prova que é um intruso; só que é desconhecido. O texto do nosso alerta deve refletir isso. [I]

**O que fazem depois**

| Produto | Resposta ao desconhecido |
|---|---|
| Firewalla | Quarentena: sem internet nem acesso à rede até aprovar, mais alarme [C, PCWorld] |
| Eero | Vai para o perfil "Unassigned", com regras que você define; desligado por padrão [C] |
| Fing Premium | Alerta e bloqueio automático [C] |
| Google | Notifica e sugere pausar, usar rede de convidados ou trocar a senha [C] |
| WiFi Guard | Alerta no PC [C] |

**MAC aleatório: o que cada um diz**
- **Fing** [B]: sinaliza como novo quando o MAC muda e recomenda desligar a função na rede de casa. https://help.fing.com/hc/en-us/articles/14557409680412
- **Firewalla** [B]: idem. Há relatos de aparelhos antigos caindo em quarentena e de repetidores que trocam o MAC. https://help.firewalla.com/hc/en-us/articles/360058853313 · https://help.firewalla.com/hc/en-us/community/posts/47898266408595
- **Eero** [C]: aparece como "Unknown"; a saída é ter regras padrão para não reconhecidos.
- **Deco** [C]: também dispara ao trocar nome ou criptografia da rede, ou ao restaurar o celular. https://tp-link.com/gr/support/faq/2952
- **WiFi Guard** [C]: a explicação mais honesta. Permite aceitar todos os endereços privados, mas avisa que um estranho também passaria em silêncio. https://www.softperfect.com/contact/knowledgebase.php?article=58

**Como os celulares realmente se comportam** (isto alivia bastante o problema)
- **iPhone, iOS 18+** [B]: em rede com WPA2 ou melhor, o padrão é "Fixo": endereço privado que **não muda** naquela rede. "Alternado" muda a cada duas semanas e é padrão só em rede fraca ou aberta. https://support.apple.com/en-us/102509
- **Android** [C]: por padrão mantém o mesmo endereço por rede até restaurar o aparelho. https://source.android.com/docs/core/connect/wifi-mac-randomization-behavior
- **Reconhecer endereço privado** [B]: segundo caractere do MAC é 2, 6, A ou E. https://documentation.meraki.com/General_Administration/Cross-Platform_Content/Meraki_and_MAC_Address_Randomization

**Fluxo que proponho** [I]
1. MAC conhecido: nada acontece.
2. MAC novo e *privado*: "Um celular ou computador com endereço disfarçado entrou. É de alguém da casa?" Sugerir candidato quando o nome anunciado coincide com um aparelho que sumiu. **Nunca aprovar sozinho pela semelhança**, porque o nome pode ser imitado.
3. MAC novo de fabricante conhecido: "Entrou um aparelho Samsung. É seu?"
4. Botões: *É meu* / *É visita* (expira) / *É o mesmo que…* (junta os registros) / *Não conheço*.
5. "Não conheço": passo a passo para trocar a senha do Wi-Fi.
6. Na primeira execução, um "censo da casa" sem alarmes.

---

## 4. O que elogiam e reclamam

**Fing**: Trustpilot 4,5/5, 1.396 avaliações [C]; App Store Brasil 4,7 com ~33 mil notas [C].
- Elogios: facilidade, sensação de controle, suporte rápido.
- Queixas: bloqueio que não bloqueia, bloqueio automático e e-mails com problema (agosto/2026), cancelamento. Em avaliação antiga (2017–2020), um brasileiro desinstalou porque os "desconhecidos" eram aparelhos dele. Também: limite de 3 varreduras, recursos que viraram pagos, aparelhos rotulados como "genéricos" [B].
- https://www.trustpilot.com/review/fing.com · https://alternativeto.net/software/fing/about

**GlassWire**: Trustpilot 2,0/5, só 42 avaliações [C].
- Elogios: o gráfico e o próprio programa.
- Queixas: cancelamento e reembolso, suporte, travamentos; vontade de clicar no gráfico e aprofundar [B, Capterra].
- https://www.trustpilot.com/review/glasswire.com · https://www.capterra.com/p/136163/GlassWire/reviews/

**Firewalla** [B, fórum próprio; C, PCWorld]
- Elogios: app acessível a leigos, sem mensalidade.
- Queixas: excesso de alarmes (jogos, envios "anormais"), silenciar é confuso, preço, sem painel web local segundo a PCWorld (o fórum cita my.firewalla.com).
- https://help.firewalla.com/hc/en-us/community/posts/360050098434

**Domotz**: G2 4,8/5, 105 avaliações [B].
- Elogios: mapa preciso e muito visual.
- Queixas: não dá para reorganizar nem colorir o mapa; com 100 aparelhos fica ilegível; não exporta bem; o que não fala SNMP some.
- https://www.g2.com/products/domotz/reviews

**UniFi** [B]: anos de pedidos no fórum por ícone próprio e reclamações de ícone errado; a versão 11 atendeu com foto [C]. Há relato de que trocar o ícone renomeava o aparelho. https://community.ui.com/questions/Custom-Icon-and-device-type/3eda070a-59cd-494e-84c1-d37ac141a226

*Avaliações são autodeclaradas e a amostra lida é pequena. Não achei discussões relevantes no Reddit.*

---

## 5. Só com o PC x exige hardware

| Função | Só software no PC | Precisa de roteador ou caixa |
|---|---|---|
| Quem está conectado agora | **Sim** (Fing, WiFi Guard) | |
| Fabricante, tipo, nome | **Sim**, com erros | |
| Alerta de aparelho novo | **Sim**, se o PC estiver ligado | 24 h: algo sempre ligado |
| Quem chegou e saiu | **Sim**, aproximado: celular dormindo parece ausente [I] | Mais exato no roteador |
| Tráfego por programa **deste PC** | **Sim** (GlassWire) | |
| Tráfego e sites **dos outros aparelhos** | Não, de forma normal [I] | **Sim** (Firewalla, UniFi) |
| Em qual ponto Wi-Fi/porta está ligado | Não de forma confiável [I] | **Sim** (UniFi, Domotz com switch gerenciado) |
| Bloquear alguém | Possível, com truque frágil | **Sim**, de forma sólida |

**Sobre bloquear pelo PC** [B]: o Fing usa ARP spoofing, ou seja, engana o aparelho para achar que o PC é o roteador. Só funciona em IPv4, com o PC sempre ligado, e alguns roteadores o impedem. https://help.fing.com/hc/en-us/articles/20183691051548-Block-and-Pause-FAQ
**Recomendação** [I]: não fazer isso na primeira versão. Pode derrubar a rede e parecer ataque para o antivírus. Melhor ensinar a trocar a senha ou bloquear no roteador.

**Implicação para o mapa** [I]: sem dados do roteador, o app não sabe as ligações reais. Deve desenhar um **mapa por cômodo ou por dono**, organizado pelo usuário, e não fingir uma topologia de cabos.

---

## 6. As 10 ideias que mais valem copiar, em ordem

A ordem é julgamento meu: valor para usuário leigo, viabilidade só com PC e apelo visual.

1. **Mapa vivo com a "cara" real de cada aparelho** (UniFi). Fotos ligadas ao roteador no centro; aceso = online, apagado = offline. É o coração do pedido "bem visual" e falta no Fing.
2. **Triagem de desconhecidos com um toque** (Firewalla, Eero). Área separada e destacada: *É meu / É visita / Não conheço*. Responde à pergunta central: tem intruso?
3. **Tratamento honesto do MAC aleatório** (WiFi Guard, melhorado). Rotular "endereço disfarçado" e permitir juntar registros. Sem isso, os falsos alarmes fazem a pessoa abandonar o app.
4. **Ficha editável: nome, foto, dono, cômodo, notas** (Fing + foto do UniFi). O reconhecimento automático sempre erra um pouco; a edição resolve de vez.
5. **"Reconhecemos certo? Sim/Não" com grau de confiança** (Fing). Mostrar "provavelmente uma TV LG", e não uma certeza falsa.
6. **Máquina do tempo** (UniFi, GlassWire). Deslizar um controle e ver o mapa de ontem às 3h. Muito visual e feita com dados que o PC já coleta.
7. **Status geral em uma frase e uma cor** (Fing). "Tudo tranquilo: 12 aparelhos, todos conhecidos." Resposta em dois segundos.
8. **Pessoas, não só máquinas** (Fing). Avatares de quem está em casa, com os aparelhos agrupados. Avisar os moradores: isso também é vigilância.
9. **Eventos em português comum, com controle de ruído** (Firewalla). "A TV da sala ligou às 20h14." Notificar só o que importa; silenciar por aparelho, com uma regra clara.
10. **Movimento e foco sob demanda** (GlassWire, Topology Spotlight). Ondas de atividade do próprio PC e filtro que apaga o irrelevante. Fica bonito e evita o mapa ilegível do Domotz.

**O que não copiar:** histórico atrás de assinatura, cancelamento escondido, alarmes demais, tabela como tela inicial, bloqueio por ARP e "nota de segurança" sem explicar o motivo.

---

## 7. Lacunas

- Não usei nenhum app; a parte visual vem de imagens promocionais (Fing, GlassWire, UniFi) e de textos. Para Firewalla, Eero, Google, Deco e Domotz, não vi as telas.
- Preço oficial da Firewalla e do eero Plus não confirmado na fonte; NetSpot sem preço atual.
- Só o Fing teve preço em reais verificado. Disponibilidade e custo dos equipamentos no Brasil não foram pesquisados.
- Não encontrei documentação de como UniFi e Google tratam MAC aleatório.
- "Não encontrado" nas tabelas significa que não achei nas fontes lidas, não que o recurso não exista.
