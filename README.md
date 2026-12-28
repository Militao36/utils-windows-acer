# Utils Windows Acer

Utilitário para notebooks Acer Predator no Windows 11: monitora o processador, limita o clock, controla a ventoinha, economiza bateria e troca de área de trabalho pelo teclado.

> [!WARNING]
> **Testado apenas no meu notebook: Acer Predator Helios Neo 16 (PHN16-72), com i9-14900HX, RTX 4070 e Windows 11.**
> Em outros modelos, use por sua conta e risco. O controle da ventoinha só funciona no PHN16-72; nos outros, o programa não envia o comando.

Não é um produto da Acer nem tem ligação com ela.

## O que faz

- **Áreas de trabalho:** `Alt+1` a `Alt+4` vão direto para a área escolhida.
- **Monitor:** clock e uso de cada núcleo, temperaturas, RPM e gráficos dos últimos 3 minutos.
- **Limite de clock:** de 3,0 a 4,5 GHz ou um valor em MHz, com uma tabela que compara temperatura e clock de cada limite.
- **Modo jogo:** ao abrir um jogo na tomada, troca o limite (padrão: 4,0 GHz) e volta ao anterior quando ele fecha.
- **Ventoinha:** acelera aos poucos conforme a temperatura, com uma curva mais silenciosa na bateria.
- **Economia:** ao tirar da tomada, muda a tela para 60 Hz e dá preferência aos E-cores. Desfaz ao voltar.

## Como usar

1. Baixe o `UtilsWindowsAcer.exe` em [Releases](../../releases/latest).
2. Abra e aceite o pedido de administrador, necessário para ler o sensor e controlar a ventoinha.
3. Para abrir junto com o Windows, clique com o botão direito no ícone perto do relógio e marque **Iniciar com o Windows**.

O `.exe` não tem assinatura digital, então o Windows pode mostrar um aviso ao abrir.

## Ventoinha

| Temperatura | Na tomada | Na bateria |
|---|---|---|
| Abaixo de 75 °C | Automático da Acer | Automático da Acer |
| 75 °C | 3700 RPM | Automático da Acer |
| 80 °C | 4325 RPM | 3700 RPM |
| 85 °C | 4950 RPM | 4150 RPM |
| 100 °C | 6200 RPM | 5500 RPM |

Se o programa fechar ou travar, ou se o sensor parar de responder, a ventoinha volta para o automático da Acer. Se o processo auxiliar for encerrado à força, ela pode ficar na última velocidade até o programa ser reaberto com o controle ligado ou o PC reiniciar.

## Compilar

Execute o `compilar.bat`. Ele usa o compilador que já vem com o Windows (.NET Framework 4), sem instalar nada.

## Créditos

Os comandos do firmware da Acer foram conferidos no driver [acer-wmi](https://github.com/torvalds/linux/blob/master/drivers/platform/x86/acer-wmi.c) do Linux.
