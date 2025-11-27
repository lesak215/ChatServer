using ChatServer.Models;
using ChatServer.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace ChatServer
{
    public class ChatServer : IDisposable
    {
        private TcpListener _listener;
        private readonly ClientManager _clientManager;
        private readonly MessageService _messageService;
        private bool _isRunning;

        public ChatServer()
        {
            _clientManager = new ClientManager();
            _messageService = new MessageService();
        }

        public async Task StartAsync(string ipAddress = "127.0.0.1", int port = 8888)
        {
            _listener = new TcpListener(IPAddress.Parse(ipAddress), port);
            _listener.Start();
            _isRunning = true;

            Console.WriteLine($"Сервер запущен на {ipAddress}:{port}");
            Console.WriteLine("Ожидание подключений...");

            try
            {
                while (_isRunning)
                {
                    TcpClient client = await _listener.AcceptTcpClientAsync();
                    _ = Task.Run(() => HandleClientAsync(client));
                }
            }
            catch (Exception ex)
            {
                if (_isRunning)
                    Console.WriteLine($"Ошибка сервера: {ex.Message}");
            }
        }

        private async Task HandleClientAsync(TcpClient client)
        {
            ClientHandler clientHandler = null;

            try
            {
                clientHandler = new ClientHandler(client);
                Console.WriteLine($"Новое подключение: {client.Client.RemoteEndPoint}");

                if (!await AuthenticateClientAsync(clientHandler))
                    return;

                await SendMessageHistoryAsync(clientHandler);
                await SendUserListToAllAsync();

                Console.WriteLine($"Пользователь {clientHandler.Info.Username} онлайн.");

                await ProcessClientMessagesAsync(clientHandler);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка обработки клиента: {ex.Message}");
            }
            finally
            {
                await HandleClientDisconnectAsync(clientHandler);
            }
        }

        private async Task<bool> AuthenticateClientAsync(ClientHandler clientHandler)
        {
            string username = await clientHandler.Reader.ReadLineAsync();

            if (string.IsNullOrWhiteSpace(username))
            {
                await clientHandler.Writer.WriteLineAsync("SYSTEM:ERROR: Имя пользователя не может быть пустым");
                return false;
            }

            if (_clientManager.IsUsernameTaken(username))
            {
                await clientHandler.Writer.WriteLineAsync("SYSTEM:ERROR: Имя пользователя уже занято");
                return false;
            }

            clientHandler.SetUsername(username);
            _clientManager.AddClient(clientHandler);

            await clientHandler.Writer.WriteLineAsync("SYSTEM:SUCCESS: Аутентификация прошла успешно");
            return true;
        }

        private async Task ProcessClientMessagesAsync(ClientHandler clientHandler)
        {
            try
            {
                while (_isRunning && clientHandler.Client.Connected)
                {
                    string message = await clientHandler.Reader.ReadLineAsync();
                    if (message == null) break;

                    if (!string.IsNullOrWhiteSpace(message))
                    {
                        await ProcessMessageAsync(message, clientHandler);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка чтения сообщений от {clientHandler.Info.Username}: {ex.Message}");
            }
        }

        private async Task ProcessMessageAsync(string message, ClientHandler sender)
        {
            if (message.StartsWith("TO:"))
            {
                await HandlePrivateMessageAsync(message, sender);
            }
            else if (message == "GET_USERS")
            {
                await SendUserListAsync(sender);
            }
            else
            {
                Console.WriteLine($"Неизвестная команда от {sender.Info.Username}: {message}");
            }
        }

        private async Task HandlePrivateMessageAsync(string message, ClientHandler sender)
        {
            try
            {
                string[] parts = message.Substring(3).Split('|');
                if (parts.Length >= 2)
                {
                    string toUsername = parts[0];
                    string messageContent = parts[1];

                    var privateMessage = new PrivateMessage(sender.Info.Username, toUsername, messageContent);
                    _messageService.AddMessage(privateMessage);

                    // Отправляем получателю
                    ClientHandler recipient = _clientManager.GetClientByUsername(toUsername);
                    if (recipient != null && recipient.Client.Connected)
                    {
                        string formattedMessage = $"PRIVATE:{sender.Info.Username}|{messageContent}|{DateTime.Now:HH:mm:ss}";
                        await recipient.Writer.WriteLineAsync(formattedMessage);
                    }

                    // Подтверждение отправителю
                    string confirmation = $"PRIVATE_SENT:{toUsername}|{messageContent}|{DateTime.Now:HH:mm:ss}";
                    await sender.Writer.WriteLineAsync(confirmation);

                    Console.WriteLine($"[PRIVATE] {sender.Info.Username} -> {toUsername}: {messageContent}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка обработки личного сообщения: {ex.Message}");
            }
        }

        private async Task SendUserListAsync(ClientHandler client)
        {
            try
            {
                string userList = "USERLIST:" + string.Join(",", _clientManager.GetOnlineUsernames());
                await client.Writer.WriteLineAsync(userList);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка отправки списка пользователей: {ex.Message}");
            }
        }

        private async Task SendUserListToAllAsync()
        {
            var tasks = _clientManager.GetAllClients()
                .Where(client => client.Client.Connected)
                .Select(SendUserListAsync)
                .ToList();

            await Task.WhenAll(tasks);
        }

        private async Task SendMessageHistoryAsync(ClientHandler client)
        {
            try
            {
                var userMessages = _messageService.GetUserMessageHistory(client.Info.Username);

                foreach (var msg in userMessages)
                {
                    string formattedMessage = msg.From == client.Info.Username
                        ? $"HISTORY_SENT:{msg.To}|{msg.Message}|{msg.Timestamp:HH:mm:ss}"
                        : $"HISTORY:{msg.From}|{msg.Message}|{msg.Timestamp:HH:mm:ss}";

                    await client.Writer.WriteLineAsync(formattedMessage);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка отправки истории: {ex.Message}");
            }
        }

        private async Task HandleClientDisconnectAsync(ClientHandler clientHandler)
        {
            if (clientHandler != null)
            {
                _clientManager.RemoveClient(clientHandler);

                if (!string.IsNullOrEmpty(clientHandler.Info.Username))
                {
                    Console.WriteLine($"Пользователь {clientHandler.Info.Username} отключился.");
                    await SendUserListToAllAsync();
                }

                clientHandler.Dispose();
            }
        }

        public void Stop()
        {
            _isRunning = false;

            foreach (var client in _clientManager.GetAllClients())
            {
                try
                {
                    client.Dispose();
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Ошибка при отключении клиента: {ex.Message}");
                }
            }

            _listener?.Stop();
            Console.WriteLine("Сервер остановлен");
        }

        public void Dispose()
        {
            Stop();
        }
    }
}