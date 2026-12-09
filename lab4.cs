using System.Diagnostics;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;

public record Parcel(string TrackingNumber, string Carrier, string City, string Status, double WeightKg, int DaysInTransit);


public record Order(string OrderId, string Customer, string TrackingNumber);

public class Program
{
    private const string InTransit = "В дорозі";
    private const string AtBranch = "У відділенні";
    private const string Received = "Отримано";
    private const string UnknownStatus = "статус невідомий";
    private const string ReportFile = "orders_report.json";

    private static List<Parcel> _parcels = new();

    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All)
    };

    // Замовлення магазину (два трек-номери не існують у жодній службі)
    private static readonly List<Order> _orders = new()
    {
        new("ORD-001", "Іваненко Олена", "SP-1001"),
        new("ORD-002", "Петренко Андрій", "ED-2003"),
        new("ORD-003", "Іваненко Олена", "P24-3002"),
        new("ORD-004", "Коваль Марія", "SP-1004"),
        new("ORD-005", "Шевчук Тарас", "ED-2006"),
        new("ORD-006", "Петренко Андрій", "P24-3005"),
        new("ORD-007", "Бондар Ірина", "SP-1007"),
        new("ORD-008", "Коваль Марія", "XX-9999"),
        new("ORD-009", "Шевчук Тарас", "P24-3008"),
        new("ORD-010", "Іваненко Олена", "ED-2001"),
        new("ORD-011", "Бондар Ірина", "ED-0000")
    };

    public static async Task Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        Console.InputEncoding = Encoding.UTF8;

        bool isRunning = true;
        while (isRunning)
        {
            Console.WriteLine();
            Console.WriteLine($"=== Відстеження посилок (завантажено посилок: {_parcels.Count}) ===");
            Console.WriteLine("1. Вихід");
            Console.WriteLine("2. Завантажити дані служб доставки (одночасно)");
            Console.WriteLine("3. Завантажити дані служб доставки (послідовно)");
            Console.WriteLine("4. Статистика за службами");
            Console.WriteLine("5. Середній термін доставки отриманих посилок");
            Console.WriteLine("6. Затримані посилки");
            Console.WriteLine("7. Замовлення клієнта");
            Console.WriteLine("8. Зберегти звіт про замовлення у JSON");
            int choice = ReadInt("Ваш вибір: ", 1, 8);

            switch (choice)
            {
                case 1: isRunning = false; break;
                case 2: await HandleLoadAsync(parallel: true); break;
                case 3: await HandleLoadAsync(parallel: false); break;
                case 4: HandleStatsByCarrier(); break;
                case 5: HandleAverageDelivery(); break;
                case 6: HandleDelayedParcels(); break;
                case 7: HandleCustomerOrders(); break;
                case 8: await HandleSaveReportAsync(); break;
            }
        }
        Console.WriteLine("До побачення!");
    }

    // ---------- Асинхронні джерела даних ----------

    private static async Task<List<Parcel>> LoadShvydkoPoshtaAsync()
    {
        await Task.Delay(2000); // імітація запиту до API служби
        const string c = "ШвидкоПошта";
        return new List<Parcel>
        {
            new("SP-1001", c, "Київ", Received, 1.2, 2),
            new("SP-1002", c, "Львів", InTransit, 3.5, 6),
            new("SP-1003", c, "Вінниця", AtBranch, 0.8, 3),
            new("SP-1004", c, "Одеса", InTransit, 5.0, 9),
            new("SP-1005", c, "Київ", Received, 2.1, 3),
            new("SP-1006", c, "Харків", Received, 0.5, 1),
            new("SP-1007", c, "Вінниця", InTransit, 1.7, 2),
            new("SP-1008", c, "Дніпро", AtBranch, 4.2, 4)
        };
    }

    private static async Task<List<Parcel>> LoadExpressDeliveryAsync()
    {
        await Task.Delay(1500);
        const string c = "ЕкспресДоставка";
        return new List<Parcel>
        {
            new("ED-2001", c, "Київ", Received, 2.4, 1),
            new("ED-2002", c, "Вінниця", Received, 1.0, 2),
            new("ED-2003", c, "Львів", AtBranch, 6.3, 3),
            new("ED-2004", c, "Одеса", InTransit, 0.9, 7),
            new("ED-2005", c, "Київ", InTransit, 3.3, 1),
            new("ED-2006", c, "Харків", Received, 1.5, 2),
            new("ED-2007", c, "Вінниця", InTransit, 2.0, 5),
            new("ED-2008", c, "Дніпро", Received, 7.8, 1),
            new("ED-2009", c, "Київ", AtBranch, 0.4, 2)
        };
    }

    private static async Task<List<Parcel>> LoadPosylka24Async()
    {
        await Task.Delay(1000);
        const string c = "Посилка24";
        return new List<Parcel>
        {
            new("P24-3001", c, "Київ", Received, 1.1, 4),
            new("P24-3002", c, "Вінниця", InTransit, 2.6, 8),
            new("P24-3003", c, "Львів", Received, 0.7, 5),
            new("P24-3004", c, "Одеса", AtBranch, 3.9, 4),
            new("P24-3005", c, "Київ", InTransit, 1.4, 10),
            new("P24-3006", c, "Харків", Received, 2.2, 3),
            new("P24-3007", c, "Вінниця", Received, 5.5, 6),
            new("P24-3008", c, "Київ", AtBranch, 0.6, 3)
        };
    }

    // ---------- Обробники пунктів меню ----------

    private static async Task HandleLoadAsync(bool parallel)
    {
        Console.WriteLine(parallel ? "Опитування служб одночасно..." : "Опитування служб послідовно...");
        var sw = Stopwatch.StartNew();

        List<Parcel>[] parts;
        if (parallel)
        {
            parts = await Task.WhenAll(LoadShvydkoPoshtaAsync(), LoadExpressDeliveryAsync(), LoadPosylka24Async());
        }
        else
        {
            parts = new[]
            {
                await LoadShvydkoPoshtaAsync(),
                await LoadExpressDeliveryAsync(),
                await LoadPosylka24Async()
            };
        }

        sw.Stop();
        _parcels = parts.SelectMany(p => p).ToList();
        Console.WriteLine($"Завантажено {_parcels.Count} посилок з {parts.Length} служб за {sw.ElapsedMilliseconds} мс.");
    }

    // Пункт 4: кількість посилок кожного статусу та загальна вага за службами
    private static void HandleStatsByCarrier()
    {
        if (!HasData()) return;

        var stats = _parcels
            .GroupBy(p => p.Carrier)
            .Select(g => new
            {
                Carrier = g.Key,
                Total = g.Count(),
                TotalWeight = g.Sum(p => p.WeightKg),
                ByStatus = g.GroupBy(p => p.Status)
                            .Select(s => new { Status = s.Key, Count = s.Count() })
                            .OrderBy(s => s.Status)
            })
            .OrderBy(s => s.Carrier);

        Console.WriteLine("Статистика за службами доставки:");
        foreach (var s in stats)
        {
            Console.WriteLine($"  {s.Carrier}: {s.Total} посилок, загальна вага {s.TotalWeight:0.0} кг");
            foreach (var st in s.ByStatus)
                Console.WriteLine($"      {st.Status}: {st.Count}");
        }

        // Додатково: місто, куди прямує найбільше посилок
        var topCity = _parcels.GroupBy(p => p.City).MaxBy(g => g.Count())!;
        Console.WriteLine($"  Найбільше посилок прямує до міста {topCity.Key}: {topCity.Count()}");
    }

    // Пункт 5: середній термін доставки отриманих посилок (синтаксис запитів)
    private static void HandleAverageDelivery()
    {
        if (!HasData()) return;

        var avg = from p in _parcels
                  where p.Status == Received
                  group p by p.Carrier into g
                  let average = g.Average(p => p.DaysInTransit)
                  orderby average, g.Key
                  select new { Carrier = g.Key, Average = average, Count = g.Count() };

        Console.WriteLine("Середній термін доставки отриманих посилок (від найшвидшої служби):");
        int place = 1;
        foreach (var a in avg)
            Console.WriteLine($"  {place++}. {a.Carrier}: {a.Average:0.0} дн. (отримано посилок: {a.Count})");
    }

    // Пункт 6: посилки "В дорозі" довше за N днів
    private static void HandleDelayedParcels()
    {
        if (!HasData()) return;

        int n = ReadInt("Кількість днів N: ", 1, int.MaxValue);
        var delayed = _parcels
            .Where(p => p.Status == InTransit && p.DaysInTransit > n)
            .OrderByDescending(p => p.DaysInTransit)
            .ThenBy(p => p.Carrier)
            .ToList();

        if (!delayed.Any())
        {
            Console.WriteLine($"Посилок у дорозі довше за {n} дн. немає.");
            return;
        }

        Console.WriteLine($"Затримані посилки (у дорозі понад {n} дн.):");
        foreach (var p in delayed)
            Console.WriteLine($"  {p.TrackingNumber,-9} {p.Carrier,-16} {p.City,-8} {p.DaysInTransit,3} дн. {p.WeightKg,5:0.0} кг");
    }

    // Пункт 7: замовлення клієнта зі статусом і містом посилки
    private static void HandleCustomerOrders()
    {
        if (!HasData()) return;

        string name = ReadNonEmpty("Ім'я клієнта: ");
        var customerOrders = _orders
            .Where(o => o.Customer.Contains(name, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (!customerOrders.Any())
        {
            Console.WriteLine("Замовлень не знайдено.");
            return;
        }

        Console.WriteLine("Замовлення клієнта:");
        foreach (var r in BuildOrderReport(customerOrders))
            Console.WriteLine($"  {r.OrderId}  {r.Customer,-16} {r.TrackingNumber,-9} {r.Status,-16} {r.City}");
    }

    // Пункт 8: збереження звіту про всі замовлення у JSON
    private static async Task HandleSaveReportAsync()
    {
        if (!HasData()) return;

        var report = new
        {
            CreatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            OrdersCount = _orders.Count,
            Orders = BuildOrderReport(_orders)
        };

        try
        {
            string json = JsonSerializer.Serialize(report, _jsonOptions);
            await File.WriteAllTextAsync(ReportFile, json);
            Console.WriteLine($"Звіт збережено у файл {Path.GetFullPath(ReportFile)}");
        }
        catch (IOException ex)
        {
            Console.WriteLine($"Не вдалося зберегти звіт: {ex.Message}");
        }
    }

    // Зв'язування замовлень із посилками. GroupJoin, щоб не втратити
    // замовлення, трек-номера яких немає в жодній службі.
    private static List<OrderReportRow> BuildOrderReport(IEnumerable<Order> orders) =>
        orders
            .GroupJoin(_parcels,
                       o => o.TrackingNumber,
                       p => p.TrackingNumber,
                       (o, ps) => new { Order = o, Parcel = ps.FirstOrDefault() })
            .OrderBy(x => x.Order.OrderId)
            .Select(x => new OrderReportRow(
                x.Order.OrderId,
                x.Order.Customer,
                x.Order.TrackingNumber,
                x.Parcel?.Carrier ?? "-",
                x.Parcel?.Status ?? UnknownStatus,
                x.Parcel?.City ?? "-"))
            .ToList();

    // ---------- Допоміжні методи ----------

    private static bool HasData()
    {
        if (_parcels.Count > 0) return true;
        Console.WriteLine("Спочатку завантажте дані служб доставки (пункт 2 або 3).");
        return false;
    }

    private static string ReadNonEmpty(string prompt)
    {
        while (true)
        {
            Console.Write(prompt);
            string? s = Console.ReadLine();
            if (!string.IsNullOrWhiteSpace(s))
                return s.Trim();
            Console.WriteLine("Значення не може бути порожнім.");
        }
    }

    private static int ReadInt(string prompt, int min, int max)
    {
        while (true)
        {
            Console.Write(prompt);
            if (int.TryParse(Console.ReadLine(), out int value) && value >= min && value <= max)
                return value;
            Console.WriteLine(max == int.MaxValue
                ? $"Введіть ціле число, не менше {min}."
                : $"Введіть ціле число від {min} до {max}.");
        }
    }
}

// Рядок звіту про замовлення
public record OrderReportRow(string OrderId, string Customer, string TrackingNumber, string Carrier, string Status, string City);
