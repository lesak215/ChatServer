using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using ChatServer.Models;

namespace ChatServer.Services
{
    public class ClientManager
    {
        private readonly List<ClientHandler> _clients;
        private readonly object _clientsLock = new object();

        public ClientManager()
        {
            _clients = new List<ClientHandler>();
        }

        public void AddClient(ClientHandler client)
        {
            lock (_clientsLock)
            {
                _clients.Add(client);
            }
        }

        public void RemoveClient(ClientHandler client)
        {
            lock (_clientsLock)
            {
                _clients.Remove(client);
            }
        }

        public bool IsUsernameTaken(string username)
        {
            lock (_clientsLock)
            {
                return _clients.Any(c =>
                    c.Info.Username?.Equals(username, StringComparison.OrdinalIgnoreCase) == true);
            }
        }

        public ClientHandler GetClientByUsername(string username)
        {
            lock (_clientsLock)
            {
                return _clients.FirstOrDefault(c =>
                c.Info.Username?.Equals(username, StringComparison.OrdinalIgnoreCase) == true);
            }
        }

        public List<string> GetOnlineUsernames()
        {
            lock (_clientsLock)
            {
                return _clients
                    .Where(c => !string.IsNullOrEmpty(c.Info.Username))
                    .Select(c => c.Info.Username)
                    .ToList();
            }
        }

        public List<ClientHandler> GetAllClients()
        {
            lock (_clientsLock)
            {
                return new List<ClientHandler>(_clients);
            }
        }

        public int GetConnectedCount()
        {
            lock (_clientsLock)
            {
                return _clients.Count;
            }
        }
    }
}