namespace Sortiment.Admin.Accounts;

/// <summary>
/// The <c>hash-password</c> command, which reads a password from standard input and writes its hash, so a deployment
/// can configure an account without other tools.
/// </summary>
internal static class PasswordCommand
{
    /// <summary>
    /// The name of the command, as the first argument.
    /// </summary>
    public const string Name = "hash-password";

    /// <summary>
    /// Runs the command.
    /// </summary>
    /// <returns>The exit code: 0 on success, 1 if no password was given.</returns>
    public static int Run(TextReader input, TextWriter output, TextWriter error)
    {
        var password = input.ReadLine();
        if (string.IsNullOrEmpty(password))
        {
            error.WriteLine("Write the password on standard input, for example: echo <password> | dotnet Sortiment.Admin.dll hash-password");
            return 1;
        }

        output.WriteLine(PasswordHash.Create(password));
        return 0;
    }
}
