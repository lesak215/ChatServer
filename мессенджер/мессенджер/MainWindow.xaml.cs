using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Media;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace ChatClient
{
    public class ChatMessage
    {
        public string Sender { get; set; }
        public string Message { get; set; }
        public string Time { get; set; }
        public Brush SenderColor { get; set; }
        public Brush BackgroundColor { get; set; }
        public HorizontalAlignment Alignment { get; set; }
    }

    public class Chat
    {
        public string Username { get; set; }
        public string LastMessage { get; set; }
        public ObservableCollection<ChatMessage> Messages { get; set; } = new ObservableCollection<ChatMessage>();
    }

    public partial class MainWindow : Window
    {
        private TcpClient client;
        private NetworkStream stream;
        private StreamReader reader;
        private StreamWriter writer;
        private CancellationTokenSource cancellationTokenSource;
        private bool isConnected = false;
        private string currentUsername;
        private SoundPlayer connectSound;
        private SoundPlayer messageSound;
        private SoundPlayer disconnectSound;

        private ObservableCollection<Chat> chats = new ObservableCollection<Chat>();
        private ObservableCollection<string> onlineUsers = new ObservableCollection<string>();
        private string selectedChatUser;

        public MainWindow()
        {
            InitializeComponent();
            cancellationTokenSource = new CancellationTokenSource();

            lbChats.ItemsSource = chats;
            lbUsers.ItemsSource = onlineUsers;

            InitializeSounds();

            // Запускаем welcome notification после полной загрузки окна
            Loaded += (s, e) => ShowMLGNotification("🔥 WELCOME TO MLG MESSENGER! 🔥");
        }

        private void InitializeSounds()
        {
            connectSound = new SoundPlayer();
            messageSound = new SoundPlayer();
            disconnectSound = new SoundPlayer();
        }

        private void PlayConnectSound()
        {
            if (cbSounds?.IsChecked == true)
            {
                SystemSounds.Beep.Play();
            }
        }

        private void PlayMessageSound()
        {
            if (cbSounds?.IsChecked == true)
            {
                SystemSounds.Exclamation.Play();
            }
        }

        private void ShowMLGNotification(string message)
        {
            // Проверяем, что элементы управления инициализированы
            if (notificationText == null || mlgNotification == null || notificationScale == null)
            {
                // Если элементы еще не созданы, откладываем уведомление
                Dispatcher.BeginInvoke(new Action(() => ShowMLGNotification(message)), DispatcherPriority.ApplicationIdle);
                return;
            }

            try
            {
                notificationText.Text = message;

                var fadeIn = new DoubleAnimation(1, TimeSpan.FromSeconds(0.3));
                var scaleIn = new DoubleAnimation(1, TimeSpan.FromSeconds(0.3));
                var fadeOut = new DoubleAnimation(0, TimeSpan.FromSeconds(0.5))
                { BeginTime = TimeSpan.FromSeconds(2) };

                mlgNotification.BeginAnimation(OpacityProperty, fadeIn);
                notificationScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleIn);
                notificationScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleIn);

                var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
                timer.Tick += (s, e) =>
                {
                    mlgNotification.BeginAnimation(OpacityProperty, fadeOut);
                    timer.Stop();
                };
                timer.Start();
            }
            catch (Exception ex)
            {
                // Игнорируем ошибки анимации, чтобы не ломать приложение
                System.Diagnostics.Debug.WriteLine($"Notification error: {ex.Message}");
            }
        }

        private void UpdateConnectionIndicator(bool connected)
        {
            if (connIndicator == null) return;

            var brush = new SolidColorBrush(connected ? Colors.Lime : Colors.Red);
            connIndicator.Background = brush;

            if (connIndicator.Effect is DropShadowEffect glow)
            {
                glow.Color = connected ? Colors.Lime : Colors.Red;
            }
        }

        private async void btnConnect_Click(object sender, RoutedEventArgs e)
        {
            if (isConnected)
            {
                Disconnect();
                return;
            }

            if (string.IsNullOrWhiteSpace(txtUsername?.Text))
            {
                ShowMLGNotification("❌ ENTER MLG USERNAME!");
                return;
            }

            try
            {
                currentUsername = txtUsername.Text.Trim();
                string ip = txtServerIP.Text;
                int port = int.Parse(txtServerPort.Text);

                client = new TcpClient();
                await client.ConnectAsync(ip, port);

                stream = client.GetStream();
                reader = new StreamReader(stream, Encoding.UTF8);
                writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true };

                await writer.WriteLineAsync(currentUsername);

                isConnected = true;
                UpdateUI();
                UpdateConnectionIndicator(true);

                if (txtStatus != null)
                    txtStatus.Text = $"🟢 CONNECTED AS {currentUsername.ToUpper()}";

                PlayConnectSound();
                ShowMLGNotification("🚀 CONNECTED TO MLG SERVER!");

                _ = Task.Run(ReceiveMessages, cancellationTokenSource.Token);

                AddSystemMessage("MLG connection established!", Colors.Cyan);
            }
            catch (Exception ex)
            {
                ShowMLGNotification($"❌ CONNECTION FAILED: {ex.Message}");
                AddSystemMessage($"Connection failed: {ex.Message}", Colors.Red);
            }
        }

        private async void ReceiveMessages()
        {
            try
            {
                while (isConnected && !cancellationTokenSource.Token.IsCancellationRequested)
                {
                    string message = await reader.ReadLineAsync();
                    if (message == null) break;

                    Dispatcher.Invoke(() => ProcessMessage(message));
                }
            }
            catch (Exception ex)
            {
                if (isConnected)
                {
                    Dispatcher.Invoke(() =>
                        AddSystemMessage($"Connection error: {ex.Message}", Colors.Red));
                }
            }
            finally
            {
                Dispatcher.Invoke(Disconnect);
            }
        }

        private void ProcessMessage(string rawMessage)
        {
            try
            {
                if (rawMessage.StartsWith("USERLIST:"))
                {
                    string usersStr = rawMessage.Substring(9);
                    string[] users = usersStr.Split(',');

                    onlineUsers.Clear();
                    foreach (string user in users)
                    {
                        if (!string.IsNullOrEmpty(user) && user != currentUsername)
                        {
                            onlineUsers.Add(user);

                            if (!chats.Exists(c => c.Username == user))
                            {
                                chats.Add(new Chat { Username = user });
                            }
                        }
                    }

                    for (int i = chats.Count - 1; i >= 0; i--)
                    {
                        if (!onlineUsers.Contains(chats[i].Username))
                        {
                            chats.RemoveAt(i);
                        }
                    }
                }
                else if (rawMessage.StartsWith("PRIVATE:"))
                {
                    string[] parts = rawMessage.Substring(8).Split('|');
                    if (parts.Length >= 2)
                    {
                        string fromUser = parts[0];
                        string messageContent = parts[1];
                        string timestamp = parts.Length >= 3 ? parts[2] : DateTime.Now.ToString("HH:mm:ss");

                        AddPrivateMessage(fromUser, messageContent, timestamp, false);
                        PlayMessageSound();

                        if (selectedChatUser != fromUser)
                        {
                            ShowMLGNotification($"💬 NEW MESSAGE FROM {fromUser.ToUpper()}");
                        }
                    }
                }
                else if (rawMessage.StartsWith("PRIVATE_SENT:"))
                {
                    string[] parts = rawMessage.Substring(13).Split('|');
                    if (parts.Length >= 2)
                    {
                        string toUser = parts[0];
                        string messageContent = parts[1];
                        string timestamp = parts.Length >= 3 ? parts[2] : DateTime.Now.ToString("HH:mm:ss");

                        AddPrivateMessage(toUser, messageContent, timestamp, true);
                    }
                }
                else if (rawMessage.StartsWith("HISTORY:") || rawMessage.StartsWith("HISTORY_SENT:"))
                {
                    bool isSent = rawMessage.StartsWith("HISTORY_SENT:");
                    string[] parts = rawMessage.Substring(isSent ? 13 : 8).Split('|');
                    if (parts.Length >= 2)
                    {
                        string otherUser = parts[0];
                        string messageContent = parts[1];
                        string timestamp = parts.Length >= 3 ? parts[2] : DateTime.Now.ToString("HH:mm:ss");

                        AddPrivateMessage(otherUser, messageContent, timestamp, isSent);
                    }
                }
                else if (rawMessage.StartsWith("SYSTEM:ERROR:"))
                {
                    string error = rawMessage.Substring(13);
                    ShowMLGNotification($"❌ {error}");
                    Disconnect();
                }
            }
            catch (Exception ex)
            {
                AddSystemMessage($"Error processing message: {ex.Message}", Colors.Red);
            }
        }

        private void AddPrivateMessage(string otherUser, string message, string timestamp, bool isSent)
        {
            var chat = chats.Find(c => c.Username == otherUser);
            if (chat == null)
            {
                chat = new Chat { Username = otherUser };
                chats.Add(chat);
            }

            chat.LastMessage = message;

            var chatMessage = new ChatMessage
            {
                Sender = isSent ? "YOU" : otherUser,
                Message = message,
                Time = timestamp,
                SenderColor = isSent ? new SolidColorBrush(Colors.Cyan) : new SolidColorBrush(Colors.Lime),
                BackgroundColor = isSent ?
                    new LinearGradientBrush(Colors.Blue, Colors.Purple, 45) :
                    new LinearGradientBrush(Colors.DarkBlue, Colors.DarkSlateBlue, 45),
                Alignment = isSent ? HorizontalAlignment.Right : HorizontalAlignment.Left
            };

            chat.Messages.Add(chatMessage);

            if (selectedChatUser == otherUser)
            {
                DisplayChat(chat);
            }

            RefreshChatsList();
        }

        private void AddSystemMessage(string message, Color color)
        {
            var systemMessage = new ChatMessage
            {
                Sender = "SYSTEM",
                Message = message,
                Time = DateTime.Now.ToString("HH:mm:ss"),
                SenderColor = new SolidColorBrush(color),
                BackgroundColor = new SolidColorBrush(Colors.DarkSlateGray),
                Alignment = HorizontalAlignment.Center
            };

            foreach (var chat in chats)
            {
                if (chat.Username == "SYSTEM" || selectedChatUser == chat.Username)
                {
                    chat.Messages.Add(systemMessage);
                }
            }

            if (selectedChatUser != null)
            {
                var currentChat = chats.Find(c => c.Username == selectedChatUser);
                if (currentChat != null)
                {
                    DisplayChat(currentChat);
                }
            }
        }

        private void DisplayChat(Chat chat)
        {
            if (icMessages == null) return;

            icMessages.ItemsSource = null;
            icMessages.ItemsSource = chat.Messages;

            if (chat.Messages.Count > 0 && svChat != null)
            {
                svChat.ScrollToBottom();
            }
        }

        private void RefreshChatsList()
        {
            var tempChats = new ObservableCollection<Chat>(chats);
            chats.Clear();
            foreach (var chat in tempChats)
            {
                chats.Add(chat);
            }
        }

        private void lbUsers_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (lbUsers.SelectedItem != null)
            {
                string selectedUser = lbUsers.SelectedItem.ToString();
                SelectChat(selectedUser);
            }
        }

        private void lbChats_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (lbChats.SelectedItem is Chat selectedChat)
            {
                SelectChat(selectedChat.Username);
            }
        }

        private void SelectChat(string username)
        {
            selectedChatUser = username;

            if (txtCurrentChat != null)
                txtCurrentChat.Text = $"🎮 CHAT WITH {username.ToUpper()}";

            var chat = chats.Find(c => c.Username == username);
            if (chat != null)
            {
                DisplayChat(chat);
            }

            if (txtMessage != null)
            {
                txtMessage.IsEnabled = true;
                txtMessage.Focus();
            }

            if (btnSend != null)
                btnSend.IsEnabled = true;

            ShowMLGNotification($"💬 CHATTING WITH {username.ToUpper()}");
        }

        private async void btnSend_Click(object sender, RoutedEventArgs e)
        {
            await SendMessage();
        }

        private async void txtMessage_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Enter && !string.IsNullOrWhiteSpace(txtMessage.Text))
            {
                await SendMessage();
            }
        }

        private async Task SendMessage()
        {
            if (!isConnected || string.IsNullOrWhiteSpace(txtMessage.Text) || string.IsNullOrEmpty(selectedChatUser))
                return;

            try
            {
                string message = txtMessage.Text.Trim();
                string formattedMessage = $"TO:{selectedChatUser}|{message}";
                await writer.WriteLineAsync(formattedMessage);
                txtMessage.Clear();

                PlayMessageSound();
            }
            catch (Exception ex)
            {
                AddSystemMessage($"Send error: {ex.Message}", Colors.Red);
                Disconnect();
            }
        }

        private void Disconnect()
        {
            try
            {
                isConnected = false;
                cancellationTokenSource?.Cancel();

                writer?.Close();
                reader?.Close();
                stream?.Close();
                client?.Close();

                Dispatcher.Invoke(() =>
                {
                    UpdateUI();
                    UpdateConnectionIndicator(false);

                    if (txtStatus != null)
                        txtStatus.Text = "🔴 OFFLINE - CONNECT TO BEGIN";

                    onlineUsers.Clear();
                    chats.Clear();

                    if (icMessages != null)
                        icMessages.ItemsSource = null;

                    if (txtCurrentChat != null)
                        txtCurrentChat.Text = "🎮 SELECT A CHAT TO BEGIN";

                    selectedChatUser = null;
                });

                ShowMLGNotification("🔴 DISCONNECTED FROM SERVER");
            }
            catch (Exception ex)
            {
                Dispatcher.Invoke(() =>
                    AddSystemMessage($"Disconnect error: {ex.Message}", Colors.Red));
            }
        }

        private void UpdateUI()
        {
            if (isConnected)
            {
                if (btnConnect != null)
                    btnConnect.Content = "🔴 DISCONNECT";

                if (txtUsername != null)
                    txtUsername.IsEnabled = false;

                if (txtServerIP != null)
                    txtServerIP.IsEnabled = false;

                if (txtServerPort != null)
                    txtServerPort.IsEnabled = false;
            }
            else
            {
                if (btnConnect != null)
                    btnConnect.Content = "🎯 CONNECT";

                if (txtMessage != null)
                    txtMessage.IsEnabled = false;

                if (btnSend != null)
                    btnSend.IsEnabled = false;

                if (txtUsername != null)
                    txtUsername.IsEnabled = true;

                if (txtServerIP != null)
                    txtServerIP.IsEnabled = true;

                if (txtServerPort != null)
                    txtServerPort.IsEnabled = true;

                cancellationTokenSource = new CancellationTokenSource();
            }
        }

        private void txtMessage_GotFocus(object sender, RoutedEventArgs e)
        {
            if (txtMessage.Text == "Type your MLG message...")
            {
                txtMessage.Text = "";
                txtMessage.Foreground = new SolidColorBrush(Colors.White);
                txtMessage.FontStyle = FontStyles.Normal;
            }
        }

        private void txtMessage_LostFocus(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtMessage.Text))
            {
                txtMessage.Text = "Type your MLG message...";
                txtMessage.Foreground = new SolidColorBrush(Colors.Gray);
                txtMessage.FontStyle = FontStyles.Italic;
            }
        }

        private void cbSounds_Checked(object sender, RoutedEventArgs e)
        {
            ShowMLGNotification("🔊 MLG SOUNDS ENABLED!");
        }

        private void cbSounds_Unchecked(object sender, RoutedEventArgs e)
        {
            ShowMLGNotification("🔇 MLG SOUNDS DISABLED!");
        }

        protected override void OnClosed(EventArgs e)
        {
            Disconnect();
            base.OnClosed(e);
        }
    }

    public static class ObservableCollectionExtensions
    {
        public static bool Exists<T>(this ObservableCollection<T> collection, Func<T, bool> predicate)
        {
            foreach (var item in collection)
            {
                if (predicate(item))
                    return true;
            }
            return false;
        }

        public static T Find<T>(this ObservableCollection<T> collection, Func<T, bool> predicate)
        {
            foreach (var item in collection)
            {
                if (predicate(item))
                    return item;
            }
            return default(T);
        }
    }
}