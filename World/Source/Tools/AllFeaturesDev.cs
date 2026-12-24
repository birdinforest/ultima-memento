// Loaded only from the isolated development world's Info/Scripts directory.
using System;
using System.Net;
using System.Linq;
using Server.Items;
using Server.Accounting;
using Server.Network;

namespace Server
{
    public static class AllFeaturesDev
    {
        [CallPriority(-1000)]
        public static void Configure()
        {
            MySettings.S_Port = Int32.Parse(Environment.GetEnvironmentVariable("UO_DEV_LOCAL_PORT"));
            MySettings.S_AutoDetect = false;
            MySettings.S_AnalyticsEnabled = false;
            MySettings.S_Address = "127.0.0.1";
            MySettings.S_ServerName = "Memento Local Dev";
        }
    }

    public static class LocalDevOwner
    {
        // Mono can skip the built-in single-key prompt on a fresh terminal.
        // Provision only the empty development world, never elevate an existing account.
        [CallPriority(-100)]
        public static void Initialize()
        {
            if (Accounts.Count != 0 || Console.IsInputRedirected)
                return;

            Console.Write("Choose a test-only DevOwner password (8-24 ASCII characters, no spaces): ");
            var password = new System.Text.StringBuilder();
            while (true)
            {
                var key = Console.ReadKey(true);
                if (key.Key == ConsoleKey.Enter)
                {
                    if (password.Length >= 8 && password.Length <= 24 &&
                        password.ToString().All(c => c >= '!' && c <= '~'))
                        break;
                    Console.Write("\nUse 8-24 ASCII characters without spaces. Try again: ");
                    password.Clear();
                    continue;
                }
                if (key.Key == ConsoleKey.Backspace && password.Length > 0)
                    password.Length--;
                else if (key.KeyChar != '\0' && key.Key != ConsoleKey.Backspace)
                    password.Append(key.KeyChar);
            }
            new Account("DevOwner", password.ToString()) { AccessLevel = AccessLevel.Owner };
            Accounts.Save(null);
            Console.WriteLine("Created local DevOwner.");
        }
    }

    public static class LocalDevListener
    {
        // SocketOptions.Initialize installs the normal public endpoint at priority 0.
        [CallPriority(1000)]
        public static void Initialize()
        {
            Listener.EndPoints = new[] { new IPEndPoint(IPAddress.Loopback, MySettings.S_Port) };

            // Empty worlds have no task manager to finish the normal startup sequence.
            if (!World.Items.Values.Any(item => item is TaskManager60Min))
            {
                MySettings.S_RunRoutinesAtStartup = false;
                Console.WriteLine("New local world: log in as Owner and run [BuildWorld once, then [Save.");
            }
        }
    }
}
