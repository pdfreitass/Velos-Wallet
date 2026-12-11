using Velos.Application.Common;

namespace Velos.Application.AccessKeys;

public static class AccessKeyErrors
{
    public static readonly AppError NotFound = new("not_found", ErrorKind.NotFound, "Chave de acesso não encontrada.");

    /// <summary>Senha errada, ou conta só do Google (sem senha): a mensagem explica os dois.</summary>
    public static readonly AppError WrongPassword = new(
        "wrong_password",
        ErrorKind.InvalidCredentials,
        "Senha incorreta. Se você entra só com o Google, crie uma senha em \"Esqueci minha senha\" e volte aqui.");
}
