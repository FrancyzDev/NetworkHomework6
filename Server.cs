using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

class UdpServer
{
    private const int port = 9000;
    private UdpClient? server;
    private ConcurrentDictionary<IPEndPoint, bool> clients = new();
    private ConcurrentDictionary<IPEndPoint, List<string>> clientGroups = new();
    private List<string> availableGroups = new List<string> {"новини", "оголошення", "технічні повідомлення"};

    public async Task StartAsync()
    {
        Console.OutputEncoding = Encoding.UTF8;
        Console.Title = "MALTSEV ARTEM СЕРВЕРНА СТОРОНА";
        await InitializeServerAsync();
        _ = Task.Run(ReceiveMessagesAsync);
        await HandleConsoleInputAsync();
    }

    private async Task InitializeServerAsync()
    {
        while (true)
        {
            try
            {
                server = new UdpClient(port);
                Console.WriteLine($"Сервер запущено на порту {port}.");
                break;
            }
            catch (SocketException)
            {
                Console.WriteLine("Не вдалося запустити сервер");
                await Task.Delay(1000);
            }
        }
    }

    private async Task ReceiveMessagesAsync()
    {
        while (true)
        {
            try
            {
                var result = await server.ReceiveAsync();
                var message = Encoding.UTF8.GetString(result.Buffer);

                if (!clients.ContainsKey(result.RemoteEndPoint))
                {
                    clients[result.RemoteEndPoint] = true;
                    clientGroups[result.RemoteEndPoint] = new List<string>();
                    Console.WriteLine($"\nНовий клієнт підключений: {result.RemoteEndPoint}");
                }

                if (message.StartsWith("/ADDGROUP:"))
                {
                    await HandleAddGroup(message, result.RemoteEndPoint);
                }
                else if (message.StartsWith("/REMOVEGROUP:"))
                {
                    await HandleRemoveGroup(message, result.RemoteEndPoint);
                }
                else if (message.StartsWith("/MYGROUPS"))
                {
                    await SendClientGroups(result.RemoteEndPoint);
                }
                else if (message.StartsWith("/ALLGROUPS"))
                {
                    await SendGroupsList(result.RemoteEndPoint);
                }
            }
            catch (Exception ex)
            {
                return;
            }
        }
    }

    private async Task HandleRemoveGroup(string message, IPEndPoint client)
    {
        var groupName = message.Substring(13).ToLower();
        if (clientGroups[client].Contains(groupName))
        {
            clientGroups[client].Remove(groupName);
            var confirmation = Encoding.UTF8.GetBytes($"/GROUPREMOVED:{groupName}");
            await server.SendAsync(confirmation, confirmation.Length, client);
        }
    }
    private async Task HandleAddGroup(string message, IPEndPoint client)
    {
        var groupName = message.Substring(10).ToLower();
        if (availableGroups.Contains(groupName) && !clientGroups[client].Contains(groupName))
        {
            clientGroups[client].Add(groupName);
            Console.WriteLine($"\nКлієнт {client} додав групу: {groupName}\n");
            var confirmation = Encoding.UTF8.GetBytes($"/GROUPADDED:{groupName}");
            await server.SendAsync(confirmation, confirmation.Length, client);
        }
    }
    private async Task SendClientGroups(IPEndPoint client)
    {
        var groupsMessage = Encoding.UTF8.GetBytes($"/MYGROUPS:{string.Join(", ", clientGroups[client])}");
        await server.SendAsync(groupsMessage, groupsMessage.Length, client);
    }

    private async Task SendGroupsList(IPEndPoint client)
    {
        var groupsMessage = Encoding.UTF8.GetBytes("/GROUPLIST:" + string.Join(", ", availableGroups));
        await server.SendAsync(groupsMessage, groupsMessage.Length, client);
    }

    private async Task BroadcastToGroupAsync(string message, string group)
    {
        var data = Encoding.UTF8.GetBytes(message);
        foreach (var client in clients.Keys)
        {
            if (clientGroups.ContainsKey(client) && clientGroups[client].Contains(group))
            {
                await server.SendAsync(data, data.Length, client);
            }
        }
    }

    private async Task BroadcastToAllAsync(string message)
    {
        var data = Encoding.UTF8.GetBytes(message);
        foreach (var client in clients.Keys)
        {
            await server.SendAsync(data, data.Length, client);
        }
    }

    private void ShowMenu()
    {
        Console.WriteLine("\nМЕНЮ СЕРВЕРА");
        Console.WriteLine("1 - Розіслати повідомлення всім клієнтам");
        Console.WriteLine("2 - Розіслати повідомлення групі");
        Console.WriteLine("3 - Видалити групу користувачу");
        Console.Write("Оберіть дію: ");
    }

    private async Task SendMessageToAllAsync()
    {
        Console.Write("Введіть повідомлення для всіх клієнтів: ");
        var message = Console.ReadLine();
        if (!string.IsNullOrEmpty(message))
        {
            var serverMessage = $"[ЕКСТРЕНЕ ПОВIДОМЕННЯ] {message}";
            await BroadcastToAllAsync(serverMessage);
            Console.WriteLine($"Повідомлення розіслано всім клієнтам: {serverMessage}");
        }
    }

    private async Task SendMessageToGroupAsync()
    {
        Console.WriteLine("Доступні групи: " + string.Join(", ", availableGroups));
        Console.Write("Введіть назву групи: ");
        var groupName = Console.ReadLine()?.ToLower();

        if (string.IsNullOrEmpty(groupName) || !availableGroups.Contains(groupName))
        {
            Console.WriteLine("Група не знайдена");
            return;
        }

        Console.Write("Введіть повідомлення: ");
        var message = Console.ReadLine();

        if (!string.IsNullOrEmpty(message))
        {
            var serverMessage = $"[{groupName.ToUpper()}] {message}";
            await BroadcastToGroupAsync(serverMessage, groupName);
            Console.WriteLine($"Повідомлення розіслано групі '{groupName}': {serverMessage}");
        }
    }

    private async Task RemoveGroupAsync()
    {
        try
        {
            Console.Write("Введіть адрес клієнта (наприклад, 127.0.0.1:56435): ");
            var clientInput = Console.ReadLine();
            if (string.IsNullOrEmpty(clientInput))
            {
                Console.WriteLine("Адрес клієнта не може бути порожнім");
                return;
            }
            if (!IPEndPoint.TryParse(clientInput, out IPEndPoint client))
            {
                Console.WriteLine("Невірний формат адресу. Використовуйте формат IP:port (наприклад, 127.0.0.1:56435)");
                return;
            }
            if (!clientGroups.ContainsKey(client))
            {
                Console.WriteLine($"Клієнт {client} не знайдений");
                return;
            }
            var clientGroupsList = clientGroups[client].ToList();
            if (clientGroupsList.Count == 0)
            {
                Console.WriteLine($"Клієнт {client} не підписаний на жодну групу");
                return;
            }
            Console.WriteLine($"Доступні групи для клієнта {client}: {string.Join(", ", clientGroupsList)}");
            var group = Console.ReadLine()?.ToLower();
            if (!clientGroups[client].Contains(group))
            {
                Console.WriteLine($"Група '{group}' не знайдена");
                return;
            }
            if (clientGroups[client].Contains(group))
            {
                clientGroups[client].Remove(group);
                Console.WriteLine($"Клієнт {client} видалений з групи '{group}'");
                string message = $"[SERVER]: Ви видалені з групи '{group}'";
                var data = Encoding.UTF8.GetBytes(message);
                await server.SendAsync(data, data.Length, client);
            }
            else
            {
                Console.WriteLine($"Клієнт {client} не знаходиться в групі '{group}'");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Помилка при видаленні клієнта з групи: {ex.Message}");
        }
    }

    private async Task HandleConsoleInputAsync()
    {
        while (true)
        {
            ShowMenu();
            var input = Console.ReadLine();
            switch (input)
            {
                case "1":
                    await SendMessageToAllAsync();
                    break; 
                case "2":
                    await SendMessageToGroupAsync();
                    break;
                case "3":
                    await RemoveGroupAsync();
                    break;
                default:
                    Console.WriteLine("Невірний вибір");
                    break;
            }
        }
    }

    static async Task Main() => await new UdpServer().StartAsync();
}