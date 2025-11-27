using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using ChatServer.Models;

namespace ChatServer.Services
{
    public class MessageService
    {
        private readonly List<PrivateMessage> _messageHistory;
        private readonly object _historyLock = new object();

        public MessageService()
        {
            _messageHistory = new List<PrivateMessage>();
        }

        public void AddMessage(PrivateMessage message)
        {
            lock (_historyLock)
            {
                _messageHistory.Add(message);
            }
        }

        public IEnumerable<PrivateMessage> GetUserMessageHistory(string username)
        {
            lock (_historyLock)
            {
                return _messageHistory
                    .Where(m => m.From == username || m.To == username)
                    .OrderBy(m => m.Timestamp)
                    .ToList();
            }
        }

        public void ClearHistory()
        {
            lock (_historyLock)
            {
                _messageHistory.Clear();
            }
        }

        public int GetHistoryCount()
        {
            lock (_historyLock)
            {
                return _messageHistory.Count;
            }
        }
    }
}
