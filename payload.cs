using System;

public class DynamicAssembly {
    public static void Main(string[] args) {
        Console.WriteLine("=== Payload executed ===");
        Console.WriteLine("Domain     : " + AppDomain.CurrentDomain.FriendlyName);
        Console.WriteLine("Machine    : " + Environment.MachineName);
        Console.WriteLine("User       : " + Environment.UserName);
        Console.WriteLine("OS         : " + Environment.OSVersion);
        Console.WriteLine("CLR        : " + Environment.Version);
        Console.WriteLine("64-bit proc: " + Environment.Is64BitProcess);
        Console.WriteLine("WorkingDir : " + Environment.CurrentDirectory);
        Console.WriteLine();

        while (true) {
            Console.Write("Type 'exit' to quit > ");
            string line = Console.ReadLine();
            if (line == null || line.Trim().ToLower() == "exit") break;
            Console.WriteLine("You typed: " + line);
        }

        Console.WriteLine("=== Payload finished ===");
    }
}
