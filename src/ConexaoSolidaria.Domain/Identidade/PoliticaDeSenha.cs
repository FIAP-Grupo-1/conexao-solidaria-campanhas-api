using System.Text;
using ConexaoSolidaria.Domain.Identidade.Excecoes;

namespace ConexaoSolidaria.Domain.Identidade;

public static class PoliticaDeSenha
{
    private const int MinimoDeCaracteres = 8;
    private const int MaximoDeBytes = 72;

    public static void Validar(string? senha)
    {
        // Runes: um emoji conta como um caractere, não como dois.
        if (string.IsNullOrWhiteSpace(senha)
            || senha.EnumerateRunes().Count() < MinimoDeCaracteres
            || ExcedeMaximo(senha))
        {
            throw new SenhaInvalidaException();
        }
    }

    /// <summary>O BCrypt ignora, em silêncio, o que passa de 72 bytes: duas senhas diferentes seriam aceitas.</summary>
    public static bool ExcedeMaximo(string senha) => Encoding.UTF8.GetByteCount(senha) > MaximoDeBytes;
}
