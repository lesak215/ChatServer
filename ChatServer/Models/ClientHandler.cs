using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using System.Net.Sockets;

namespace ChatServer.Models
{
    public class ClientHandler : IDisposable
    {
        public TcpClient Client { get; }
        public StreamReader Reader { get; }
        public StreamWriter Writer { get; }
        public ClientInfo Info { get; }

        public ClientHandler(TcpClient client)
        {
            Client = client;
            var stream = client.GetStream();
            Reader = new StreamReader(stream, Encoding.UTF8);
            Writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true };
            Info = new ClientInfo();
        }

        public void SetUsername(string username)
        {
            Info.Username = username?.Trim();
        }

        public void Dispose()
        {
            Reader?.Close();
            Writer?.Close();
            Client?.Close();
        }
    }
}