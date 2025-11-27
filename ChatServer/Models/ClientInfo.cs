using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ChatServer.Models
{
    public class ClientInfo
    {
        public string ClientId { get; }
        public string Username { get; set; }
        public DateTime ConnectedAt { get; }

        public ClientInfo()
        {
            ClientId = Guid.NewGuid().ToString();
            ConnectedAt = DateTime.Now;
        }
    }
}