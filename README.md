# Utils Windows Acer

Utilitário para notebooks Acer Predator no Windows 11: monitora o processador, limita o clock, controla a ventoinha, economiza bateria e troca de área de trabalho pelo teclado.

> [!WARNING]
> **Testado apenas no meu notebook: Acer Predator Helios Neo 16 (PHN16-72), com i9-14900HX, RTX 4070 e Windows 11.**
> Em outros modelos, use por sua conta e risco. O controle da ventoinha só funciona no PHN16-72; nos outros, o programa não envia o comando.

Não é um produto da Acer nem tem ligação com ela.

## O que faz

- **Áreas de trabalho:** `Alt+1` a `Alt+4` vão direto para a área escolhida.
- **Monitor:** a aba **Visão geral** mostra temperaturas, clock, RPM, gráficos dos últimos 3 minutos e os ajustes. A aba **Núcleos** mostra o clock e o uso de cada núcleo.
- **Limite de clock:** valores prontos de 3,0 a 4,2 GHz ou outro à sua escolha, com uma tabela que compara temperatura e clock de cada limite.
- **Modo jogo:** ao abrir um jogo na tomada, troca o limite (padrão: 4,0 GHz) e volta ao anterior quando ele fecha. [Veja quais jogos ele reconhece](#modo-jogo).
- **Ventoinha:** acelera aos poucos conforme a temperatura, com uma curva mais silenciosa na bateria.
- **Economia:** ao tirar da tomada, muda a tela para 60 Hz e dá preferência aos E-cores. Desfaz ao voltar.

## Como usar

1. Baixe o `UtilsWindowsAcer.exe` em [Releases](../../releases/latest).
2. Abra e aceite o pedido de administrador, necessário para ler o sensor e controlar a ventoinha.
3. Para abrir junto com o Windows, clique com o botão direito no ícone perto do relógio e marque **Iniciar com o Windows**.

O `.exe` não tem assinatura digital, então o Windows pode mostrar um aviso ao abrir.

## Modo jogo

O programa reconhece sozinho:

- jogos nas pastas da Steam, Epic, Riot, Xbox, GOG, EA, Ubisoft, Rockstar, Amazon e itch.io;
- a maioria dos jogos feitos em Unreal Engine e em Unity, de qualquer loja;
- jogos da Battle.net, Roblox, Minecraft, Genshin Impact e alguns emuladores;
- os jogos que o próprio Windows já identificou.

A lista completa está em [`recursos/jogos.txt`](recursos/jogos.txt). Nem todos foram testados um a um.

**Seu jogo não foi reconhecido?** No menu **Jogos > Adicionar um jogo**, escolha o `.exe` dele: vale na hora, só no seu PC. Para incluir na lista de todos, use **Jogos > Sugerir um jogo para todos**.

## Ventoinha

| Temperatura | Na tomada | Na bateria |
|---|---|---|
| Abaixo de 70 °C | Automático da Acer | Automático da Acer |
| 70 °C | 3700 RPM | Automático da Acer |
| 75 °C | 3850 RPM | Automático da Acer |
| 80 °C | 4300 RPM | 3700 RPM |
| 85 °C | 4950 RPM | 4150 RPM |
| 100 °C | 6200 RPM | 5500 RPM |

Se o programa fechar ou travar, ou se o sensor parar de responder, a ventoinha volta para o automático da Acer. Se o processo auxiliar for encerrado à força, ela pode ficar na última velocidade até o programa ser reaberto com o controle ligado ou o PC reiniciar.

## Compilar

Execute o `compilar.bat`. Ele usa o compilador que já vem com o Windows (.NET Framework 4), sem instalar nada.

### Pastas

| Pasta | Conteúdo |
|---|---|
| `src/Interface` | Janela, controles e ícone perto do relógio |
| `src/Hardware` | Sensores, clock e ventoinha |
| `src/Energia` | Limite de clock, taxa da tela e economia |
| `src/Jogos` | Detecção de jogos e troca do limite |
| `src/AreasDeTrabalho` | Troca de área pelo teclado |
| `src/Sistema` | Preferências, inicialização e links |
| `recursos` | Lista de jogos, ícone e manifesto |

## Contribuir

Quer adicionar um jogo, corrigir algo ou testar em outro Acer? Veja o [guia de contribuição](CONTRIBUTING.md). Para jogos, basta uma linha em `recursos/jogos.txt`.

## Problemas

Use **Relatar um problema** no menu do programa ou abra uma [issue](../../issues/new?template=problema.md).

## Créditos

Os comandos do firmware da Acer foram conferidos no driver [acer-wmi](https://github.com/torvalds/linux/blob/master/drivers/platform/x86/acer-wmi.c) do Linux.
