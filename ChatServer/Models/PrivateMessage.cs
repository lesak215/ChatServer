using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ChatServer.Models
{
    public class PrivateMessage
    {
        public string From { get; set; }
        public string To { get; set; }
        public string Message { get; set; }
        public DateTime Timestamp { get; set; }

        public PrivateMessage(string from, string to, string message)
        {
            From = from;
            To = to;
            Message = message;
            Timestamp = DateTime.Now;
        }
    }
}