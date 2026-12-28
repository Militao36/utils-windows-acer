# Utils Windows Acer

Utilitário para notebooks Acer Predator e Nitro no Windows 11: monitora o processador, limita o clock, controla a ventoinha, economiza bateria e troca de área de trabalho pelo teclado.

> [!WARNING]
> **Testado apenas no meu notebook: Acer Predator Helios Neo 16 (PHN16-72), com i9-14900HX, RTX 4070 e Windows 11.**
> Em outros modelos, use por sua conta e risco. Veja o que esperar em cada um em [Modelos](#modelos).

Não é um produto da Acer nem tem ligação com ela.

## O que faz

- **Áreas de trabalho:** `Alt+1` a `Alt+4` vão direto para a área escolhida.
- **Monitor:** a aba **Visão geral** mostra temperaturas, clock, RPM, gráficos dos últimos 3 minutos e os ajustes. A aba **Núcleos** mostra o clock e o uso de cada núcleo, e a **Sistema**, o consumo em watts e o uso de memória RAM e de vídeo.
- **Limite de clock:** valores prontos de 3,0 a 4,2 GHz ou outro à sua escolha, com uma tabela que compara temperatura e clock de cada limite.
- **Modo jogo:** ao abrir um jogo na tomada, troca o limite (padrão: 4,0 GHz) e volta ao anterior quando ele fecha. [Veja quais jogos ele reconhece](#modo-jogo).
- **Ventoinha:** perfis Silencioso, Equilibrado e Máximo, ou o automático da Acer. [Veja as curvas](#ventoinha).
- **Modo da Acer:** troca entre Silencioso, Equilibrado, Desempenho, Turbo e Eco, como a tecla do PredatorSense.
- **Bateria:** para a carga em 80%, se o notebook tiver essa função.
- **Avisos:** temperatura no ícone perto do relógio, aviso de processador muito quente, resumo ao fechar um jogo e aviso de versão nova. Cada um pode ser desligado na aba **Sistema**.
- **Economia:** ao tirar da tomada, muda a tela para 60 Hz e dá preferência aos E-cores. Desfaz ao voltar.

## Modelos

| Modelo | Ventoinha | Situação |
|---|---|---|
| Predator Helios Neo 16 (PHN16-72) | Sim | Testado |
| Nitro 5 (AN515-58) | Experimental | **Ainda não testado** |
| Nitro V 15 (ANV15-51 e ANV15-41) | Experimental | **Ainda não testado** |
| Outros Acer | Não: fica no automático da Acer | Não testado |

- **Experimental:** o modelo aceita os mesmos comandos, segundo o driver do Linux (AN515-58 e ANV15-51) ou outro projeto aberto (ANV15-41). O programa avisa antes de ligar.
- Limite de clock, modo jogo, economia, taxa da tela e troca de área usam só recursos do Windows. O limite de clock pode não ter efeito em processadores AMD.
- O modo da Acer está liberado no PHN16-72, no AN515-58 e no ANV15-51. O limite de 80% aparece quando o próprio notebook informa que tem a função.
- O consumo do processador depende do Windows e do processador; o da placa de vídeo, de uma NVIDIA. O do PC inteiro só existe fora da tomada.
- Temperatura e RPM dependem do sensor da Acer, que pode não existir em alguns modelos.

Para ver o seu modelo, abra o PowerShell e execute `(Get-CimInstance Win32_ComputerSystem).Model`. Testou em um Nitro? [Conte como foi](../../issues/new?template=modelo.md).

## Como usar

1. Baixe o `UtilsWindowsAcer-Instalador.exe` em [Releases](../../releases/latest). Se preferir sem instalador, o `UtilsWindowsAcer.exe` instala o necessário ao abrir.
2. Abra e aceite o pedido de administrador. Ele aparece só ao instalar, atualizar ou remover.
3. Para abrir junto com o Windows, clique com o botão direito no ícone perto do relógio e marque **Iniciar com o Windows**.

O `.exe` não tem assinatura digital, então o Windows pode mostrar um aviso ao abrir. Para conferir se o arquivo é o original, execute `Get-FileHash` com o nome do arquivo no PowerShell e compare com o SHA-256 da página da versão, quando informado.

Para remover, use os aplicativos instalados do Windows ou clique com o botão direito no ícone e escolha **Desinstalar**.

## Segurança

- A tela roda sem privilégio de administrador. Só o leitor do sensor tem, porque o firmware da Acer exige.
- O leitor fica em Arquivos de Programas, onde só administradores gravam, e inicia com o Windows na conta SYSTEM. Sem o programa aberto, ele não lê nem muda nada.
- Ele só aceita escolhas de uma lista fixa: o perfil da ventoinha, o modo da Acer e ligar ou desligar o limite de 80%. A velocidade é decidida por ele, conforme a temperatura.
- Uma vez por dia, o programa pergunta ao GitHub qual é a última versão. Ele não envia dados seus nem baixa nada, e dá para desligar na aba **Sistema**.

## Modo jogo

O programa reconhece sozinho:

- jogos nas pastas da Steam, Epic, Riot, Xbox, GOG, EA, Ubisoft, Rockstar, Amazon e itch.io;
- a maioria dos jogos feitos em Unreal Engine e em Unity, de qualquer loja;
- jogos da Battle.net, Roblox, Minecraft, Genshin Impact e alguns emuladores;
- os jogos que o próprio Windows já identificou.

A lista completa está em [`recursos/jogos.txt`](recursos/jogos.txt). Nem todos foram testados um a um.

**Seu jogo não foi reconhecido?** No menu **Jogos > Adicionar um jogo**, escolha o `.exe` dele: vale na hora, só no seu PC. Para incluir na lista de todos, use **Jogos > Sugerir um jogo para todos**.

## Ventoinha

| Perfil | O que faz |
|---|---|
| Automática (Acer) | O programa não mexe na ventoinha |
| Silencioso | Começa aos 80 °C na tomada e 85 °C na bateria, e sobe menos |
| Equilibrado | Começa aos 70 °C na tomada e 80 °C na bateria |
| Máximo | As duas ventoinhas em 100% o tempo todo |

A escolha vale também com a tela fechada e ao iniciar com o Windows. Ao trocar de perfil, a Acer assume por alguns segundos antes de o novo começar.

No PHN16-72, com o RPM medido, o **Equilibrado** segue esta tabela:

| Temperatura | Na tomada | Na bateria |
|---|---|---|
| Abaixo de 70 °C | Automático da Acer | Automático da Acer |
| 70 °C | 3700 RPM | Automático da Acer |
| 75 °C | 3850 RPM | Automático da Acer |
| 80 °C | 4300 RPM | 3700 RPM |
| 85 °C | 4950 RPM | 4150 RPM |
| 100 °C | 6200 RPM | 5500 RPM |

O **Silencioso** vai de 3700 RPM aos 80 °C a 4500 RPM aos 90 °C e 6200 RPM aos 100 °C na tomada; na bateria, de 3700 RPM aos 85 °C a 5500 RPM aos 100 °C.

Nos Nitro, a curva é em porcentagem, porque o RPM de cada velocidade ainda não foi medido. Na tomada: 30% aos 75 °C, 55% aos 85 °C e 100% aos 95 °C. Na bateria, começa aos 82 °C. O Silencioso começa aos 82 °C na tomada e aos 85 °C na bateria. Se a ventoinha ficar mais lenta do que estava no automático, o programa acelera.

Se o programa fechar ou travar, ou se o sensor parar de responder, a ventoinha volta para o automático da Acer. Se o leitor do sensor for encerrado à força, o que exige administrador, ela pode ficar na última velocidade até o programa ser reaberto com o controle ligado ou o PC reiniciar.

## Compilar

1. Instale o [.NET SDK 10](https://dotnet.microsoft.com/download) ou mais novo.
2. Execute o `compilar.bat`: ele gera o `UtilsWindowsAcer.exe` e o `UtilsWindowsAcer-Instalador.exe`, e mostra o SHA-256 dos dois. Para editar, abra o `UtilsWindowsAcer.csproj`. A versão fica no `Directory.Build.props`.

O código usa C# 14 e gera um `.exe` para o .NET Framework 4.8, que já vem no Windows 11. Por isso, quem só usa o programa não instala nada.

### Pastas

| Pasta | Conteúdo |
|---|---|
| `src/Interface` | Janela, controles e ícone perto do relógio |
| `src/Hardware` | Sensores, clock e ventoinha |
| `src/Energia` | Limite de clock, taxa da tela e economia |
| `src/Jogos` | Detecção de jogos e troca do limite |
| `src/AreasDeTrabalho` | Troca de área pelo teclado |
| `src/Sistema` | Preferências, instalação do leitor do sensor, inicialização e links |
| `instalador` | Projeto do instalador |
| `recursos` | Lista de jogos, ícone e manifesto |

## Contribuir

Quer adicionar um jogo, corrigir algo ou testar em outro Acer? Veja o [guia de contribuição](CONTRIBUTING.md). Para jogos, basta uma linha em `recursos/jogos.txt`.

## Problemas

Use **Relatar um problema** no menu do programa ou abra uma [issue](../../issues/new?template=problema.md).

## Créditos

Os comandos do firmware da Acer foram conferidos no driver [acer-wmi](https://github.com/torvalds/linux/blob/master/drivers/platform/x86/acer-wmi.c) do Linux. O suporte ao ANV15-41 se baseia no projeto [linux-acer-nitro-fan-control](https://github.com/KahnSvaer/linux-acer-nitro-fan-control), e o limite de carga, no [acer-wmi-battery](https://github.com/frederik-h/acer-wmi-battery).
