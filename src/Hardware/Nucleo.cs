// Clock e uso de um processador lógico.
class Nucleo
{
    public int Indice;         // número do processador lógico no Windows
    public int Fisico;         // processadores lógicos com o mesmo valor dividem um núcleo
    public bool Desempenho;    // true = P-core, false = E-core
    public double Mhz, Uso;
}
