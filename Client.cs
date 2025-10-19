using System.Net;
using System.Net.Sockets;
using System.Text;

class UdpChatClient
{
    private const string serverIp = "127.0.0.1";
    private const int serverPort = 9000;
    private UdpClient? client;
    private IPEndPoint? serverEndPoint;
    private List<string> myGroups = new List<string> { };
    private bool isRunning = true;

    public async Task StartAsync()
    {
        Console.OutputEncoding = Encoding.UTF8;
        Console.Title = "MALTSEV ARTEM КЛІЄНТСЬКА СТОРОНА";

        await InitializeClientAsync();
        _ = Task.Run(ReceiveMessagesAsync);
        await HandleUserInputAsync();
    }

    private async Task InitializeClientAsync()
    {
        try
        {
            // Використовуємо конструктор з портом 0 для автоматичного вибору вільного порту
            client = new UdpClient(0);
            serverEndPoint = new IPEndPoint(IPAddress.Parse(serverIp), serverPort);

            // Отримуємо локальний порт, на якому працює клієнт
            var localPort = ((IPEndPoint)client.Client.LocalEndPoint).Port;

            Console.WriteLine($"підключено до сервера {serverIp}:{serverPort}");
            Console.WriteLine($"клієнт працює на порту: {localPort}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"помилка ініціалізації клієнта: {ex.Message}");
            throw;
        }
    }

    private async Task ReceiveMessagesAsync()
    {
        while (isRunning)
        {
            try
            {
                var result = await client.ReceiveAsync();
                var message = Encoding.UTF8.GetString(result.Buffer);

                ProcessServerMessage(message);
            }
            catch (ObjectDisposedException)
            {
                // Клієнт був закритий, це нормально при виході
                break;
            }
            catch (Exception ex)
            {
                if (isRunning)
                {
                    Console.WriteLine($"помилка отримання повідомлення: {ex.Message}");
                }
            }
        }
    }

    private void ProcessServerMessage(string message)
    {
        if (message.StartsWith("/GROUPADDED:"))
        {
            var groupName = message.Substring(12);
            if (!myGroups.Contains(groupName))
            {
                myGroups.Add(groupName);
                Console.WriteLine($"\nДодано групу: {groupName}");
                Console.WriteLine($"Ваші групи: {string.Join(", ", myGroups)}");
            }
        }
        else if (message.StartsWith("/GROUPREMOVED:"))
        {
            var groupName = message.Substring(14);
            if (myGroups.Remove(groupName))
            {
                Console.WriteLine($"\nВидалено групу: {groupName}");
                Console.WriteLine($"Ваші групи: {string.Join(", ", myGroups)}");
            }
        }
        else if (message.StartsWith("/MYGROUPS:"))
        {
            var groups = message.Substring(10).Split(',');
            myGroups = groups.Where(g => !string.IsNullOrEmpty(g)).ToList();
            Console.WriteLine($"\nКористувацькi групи: {string.Join(",", myGroups)}");
        }
        else if (message.StartsWith("/GROUPLIST:"))
        {
            var groups = message.Substring(11).Split(',');
            myGroups = groups.Where(g => !string.IsNullOrEmpty(g)).ToList();
            Console.WriteLine($"\nВсi групи: {string.Join(",", myGroups)}");
        }
        else
        {
            Console.WriteLine($"\n{message}");
        }
    }

    private async Task HandleUserInputAsync()
    {
        ShowMenu();

        while (isRunning)
        {
            try
            {
                var input = Console.ReadLine();

                if (string.IsNullOrEmpty(input)) continue;

                if (input.StartsWith("/addgroup "))
                {
                    await AddGroupAsync(input.Substring(10));
                }
                else if (input.StartsWith("/removegroup "))
                {
                    await RemoveGroupAsync(input.Substring(13));
                }
                else if (input == "/mygroups")
                {
                    await ShowMyGroupsAsync();
                }
                else if (input == "/allgroups")
                {
                    await ShowAllGroupsAsync();
                }
                else if (input == "/help")
                {
                    ShowMenu();
                }
                else
                {
                    await SendMessageAsync(input);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Помилка: {ex.Message}");
            }
        }
    }

    private async Task AddGroupAsync(string groupName)
    {
        if (string.IsNullOrWhiteSpace(groupName))
        {
            Console.WriteLine("Назва групи не може бути порожньою");
            return;
        }

        var groupMessage = Encoding.UTF8.GetBytes($"/ADDGROUP:{groupName.Trim()}");
        await client.SendAsync(groupMessage, groupMessage.Length, serverEndPoint);
    }

    private async Task RemoveGroupAsync(string groupName)
    {
        if (string.IsNullOrWhiteSpace(groupName))
        {
            Console.WriteLine("Назва групи не може бути порожньою");
            return;
        }

        var groupMessage = Encoding.UTF8.GetBytes($"/REMOVEGROUP:{groupName.Trim()}");
        await client.SendAsync(groupMessage, groupMessage.Length, serverEndPoint);
    }

    private async Task ShowMyGroupsAsync()
    {
        var groupsMessage = Encoding.UTF8.GetBytes("/MYGROUPS");
        await client.SendAsync(groupsMessage, groupsMessage.Length, serverEndPoint);
    }

    private async Task ShowAllGroupsAsync()
    {
        var groupsMessage = Encoding.UTF8.GetBytes("/ALLGROUPS");
        await client.SendAsync(groupsMessage, groupsMessage.Length, serverEndPoint);
    }

    private async Task SendMessageAsync(string message)
    {
        try
        {
            var data = Encoding.UTF8.GetBytes(message);
            await client.SendAsync(data, data.Length, serverEndPoint);
            Console.WriteLine("Повідомлення відправлено");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Помилка: {ex.Message}");
        }
    }

    private void ShowMenu()
    {
        Console.WriteLine("\n=== МЕНЮ КОРИСТУВАЧА ===");
        Console.WriteLine("/addgroup [назва] - додати групу");
        Console.WriteLine("/removegroup [назва] - видалити групу");
        Console.WriteLine("/mygroups - показати мої групи");
        Console.WriteLine("/allgroups - показати всі доступні групи");
        Console.WriteLine($"Поточні групи: {string.Join(", ", myGroups)}");
    }

    static async Task Main()
    {
        try
        {
            await new UdpChatClient().StartAsync();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Помилка: {ex.Message}");
        }
    }
}