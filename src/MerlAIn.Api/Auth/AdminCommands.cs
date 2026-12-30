using System.Text;

namespace MerlAIn.Api.Auth;

/// <summary>`--admin-setup` and `--admin-reset`, run on the host; the password is read from stdin.</summary>
public static class AdminCommands
{
    public const string Setup = "--admin-setup";
    public const string Reset = "--admin-reset";

    public static async Task<int> RunAsync(string command, string[] args, IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var accounts = scope.ServiceProvider.GetRequiredService<AccountService>();
        try
        {
            if (command == Setup)
            {
                var username = Option(args, "--username") ?? "mj";
                await accounts.SetupAsync(username, ReadPassword());
                Console.WriteLine($"Compte « {username} » créé.");
            }
            else
            {
                await accounts.ResetPasswordAsync(ReadPassword());
                Console.WriteLine("Mot de passe changé ; toutes les sessions sont fermées.");
            }

            return 0;
        }
        catch (InvalidOperationException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    private static string? Option(string[] args, string name)
    {
        var index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }

    private static string ReadPassword()
    {
        if (Console.IsInputRedirected)
        {
            return Console.In.ReadLine() ?? "";
        }

        Console.Write($"Mot de passe (au moins {AccountService.MinimumPasswordLength} caractères) : ");
        var password = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                return password.ToString();
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                if (password.Length > 0)
                {
                    password.Length--;
                }
            }
            else if (!char.IsControl(key.KeyChar))
            {
                password.Append(key.KeyChar);
            }
        }
    }
}
