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
2. Execute o `compilar.bat`. Ele usa o compilador do Windows, que aceita **C# 5**: sem `$"texto"` nem `?.`.
3. Teste o programa e abra o Pull Request contando o que mudou e em qual notebook testou.

## Outros modelos de Acer

O controle da ventoinha está liberado só para o PHN16-72, o único testado. Se quiser ajudar com outro modelo, [abra uma issue](../../issues/new?template=problema.md) antes: um comando errado pode deixar a ventoinha na velocidade errada.
