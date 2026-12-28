using System.Diagnostics;

// Endereços do projeto no GitHub.
static class Projeto
{
    public const string Pagina = "https://github.com/Militao36/utils-windows-acer";
    public const string NovoProblema = Pagina + "/issues/new?template=problema.md";
    public const string SugerirJogo = Pagina + "/issues/new?template=jogo.md";
    public const string Contribuir = Pagina + "/blob/main/CONTRIBUTING.md";

    public static void Abrir(string alvo)
    {
        Process.Start(new ProcessStartInfo(alvo) { UseShellExecute = true })?.Dispose();
    }
}
