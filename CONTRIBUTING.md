# Como contribuir

Toda ajuda é bem-vinda: jogos, correções, ideias e testes em outros notebooks Acer.

## Adicionar um jogo

**Sem programar:** abra a issue [Sugerir um jogo](../../issues/new?template=jogo.md).

**Com Pull Request:** acrescente uma linha em [`recursos/jogos.txt`](recursos/jogos.txt). O começo do arquivo explica cada tipo:

```text
jogo: NomeDoJogo.exe
pasta: \Pasta Da Loja\
ignorar: LauncherQueNaoEJogo.exe
```

- Prefira o `.exe` do jogo, não o do launcher.
- Não coloque caminhos do seu PC, como `C:\Users\seu-nome`.
- Conte no Pull Request se você testou com o jogo aberto.

## Mudar o código

1. Faça um fork e crie uma branch.
2. Instale o [.NET SDK 10](https://dotnet.microsoft.com/download) ou mais novo e execute o `compilar.bat`. O código usa **C# 14** com .NET Framework 4.8, então algumas classes novas do .NET não existem aqui.
3. Teste o programa e abra o Pull Request contando o que mudou e em qual notebook testou.

## Outros modelos de Acer

**Tem um Nitro 5 ou Nitro V 15?** O maior favor é testar e [contar como foi](../../issues/new?template=modelo.md).

Para liberar a ventoinha em outro modelo, acrescente o nome dele em [`src/Hardware/Modelo.cs`](src/Hardware/Modelo.cs). Só faça isso se houver prova de que ele aceita os mesmos comandos, como uma entrada com `pwm` no driver [acer-wmi](https://github.com/torvalds/linux/blob/master/drivers/platform/x86/acer-wmi.c) do Linux. Um comando errado pode deixar a ventoinha na velocidade errada.
