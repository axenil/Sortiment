using Sortiment.Admin;
using Sortiment.Admin.Accounts;

if (args is [PasswordCommand.Name, ..])
{
    return PasswordCommand.Run(Console.In, Console.Out, Console.Error);
}

await SortimentAdmin.Build(args).RunAsync();
return 0;
