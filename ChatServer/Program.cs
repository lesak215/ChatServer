using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace ChatServer
{
    class Program
    {
        static async Task Main(string[] args)
        {
            using var server = new ChatServer();

            Console.CancelKeyPress += (sender, e) =>
            {
                e.Cancel = true;
                Console.WriteLine("\nОстановка сервера...");
                server.Stop();
            };

            try
            {
                string ip = args.Length > 0 ? args[0] : "127.0.0.1";
                int port = args.Length > 1 ? int.Parse(args[1]) : 8888;

                await server.StartAsync(ip, port);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Критическая ошибка: {ex.Message}");
            }

            Console.WriteLine("Нажмите любую клавишу для выхода...");
            Console.ReadKey();
        }
    }
}