using System.Runtime.InteropServices;

// Memória RAM do PC.
static class Memoria
{
    public struct Estado
    {
        public double Usada, Total; // em GB
        public readonly double Uso => Total > 0 ? Usada / Total * 100 : 0;
    }

    public static Estado Ler()
    {
        const double GB = 1024.0 * 1024 * 1024;
        var m = new MEMORYSTATUSEX { Tamanho = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX)) };
        return GlobalMemoryStatusEx(ref m) ? new Estado { Total = m.Total / GB, Usada = (m.Total - m.Livre) / GB } : default;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MEMORYSTATUSEX
    {
        public uint Tamanho, Uso;
        public ulong Total, Livre, TotalPagina, LivrePagina, TotalVirtual, LivreVirtual, LivreEstendida;
    }

    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);
}
