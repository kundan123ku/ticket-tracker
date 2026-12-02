using Microsoft.AspNetCore.Identity;

// Prints the hash to put in Auth__PasswordHash. Run: dotnet run --project backend/PasswordHasher
Console.Error.Write("Password: "); // stderr, so only the hash goes to stdout
var password = Console.ReadLine();

if (string.IsNullOrEmpty(password))
{
    Console.Error.WriteLine("The password cannot be empty.");
    return 1;
}

Console.WriteLine(new PasswordHasher<string>().HashPassword("user", password));
return 0;
