using System;

// Endereços do projeto no GitHub.
static class Projeto
{
    public const string Pagina = "https://github.com/Militao36/utils-windows-acer";
    public const string NovoProblema = Pagina + "/issues/new?template=problema.md";
    public const string SugerirJogo = Pagina + "/issues/new?template=jogo.md";
    public const string Contribuir = Pagina + "/blob/main/CONTRIBUTING.md";

    // Este programa é administrador, e o que ele abre também seria. Pedir ao Explorer, que não é,
    // faz o navegador abrir como sempre.
    public static void Abrir(string alvo)
    {
        const int Desktop = 8, ComObjeto = 1;
        dynamic janelas = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39")));
        int id = 0;
        dynamic areaDeTrabalho = janelas.FindWindowSW(0, 0, Desktop, ref id, ComObjeto);
        if (areaDeTrabalho == null) throw new InvalidOperationException("o Explorer não respondeu");
        areaDeTrabalho.Document.Application.ShellExecute(alvo);
    }
}
