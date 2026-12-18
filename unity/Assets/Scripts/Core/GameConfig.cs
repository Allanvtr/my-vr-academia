using System;
public class GameConfig
{
    public Guid? OperationId = null;
    public int Tempo = 0;
    public string Fase = "";
    public int Publico = 10;
    public int Ruido = 0; // 0 a 10; 0 é silêncio
    public int Brilho = 10; // 0 a 10; 10 mantém a sala como foi montada
    public int Semente = 0; // 0 = derivada do OperationId
}