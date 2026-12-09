using System.Globalization;
using System.Text;

public interface IHasAmount
{
    decimal Amount { get; }
}

// Окрема витрата
public class Expense : IHasAmount
{
    public string Category { get; }
    public string Shop { get; }
    public decimal Amount { get; }
    public DateTime Date { get; }

    public Expense(string category, string shop, decimal amount, DateTime date)
    {
        if (string.IsNullOrWhiteSpace(category))
            throw new ArgumentException("Категорія не може бути порожньою.");
        if (string.IsNullOrWhiteSpace(shop))
            throw new ArgumentException("Магазин не може бути порожнім.");
        if (amount <= 0)
            throw new ArgumentException("Сума має бути додатною.");

        Category = category.Trim();
        Shop = shop.Trim();
        Amount = amount;
        Date = date;
    }

    public override string ToString() =>
        $"{Date:dd.MM.yyyy}  {Category,-12} {Shop,-12} {Amount,10:0.00} грн";
}

// Дані події перевищення бюджету
public class BudgetExceededEventArgs<T> : EventArgs where T : IHasAmount
{
    public T Item { get; }        // запис, що спричинив перевищення
    public decimal Total { get; } // загальна сума після додавання
    public decimal Budget { get; } // встановлений бюджет

    public BudgetExceededEventArgs(T item, decimal total, decimal budget)
    {
        Item = item;
        Total = total;
        Budget = budget;
    }
}

// Узагальнений журнал витрат
public class ExpenseLog<T> where T : IHasAmount
{
    private readonly List<T> items = new();
    private Func<T, string>? grouping; // необов'язкове правило групування

    public decimal Budget { get; }
    public int Count => items.Count;

    public event EventHandler<BudgetExceededEventArgs<T>>? BudgetExceeded;

    public ExpenseLog(decimal budget)
    {
        if (budget <= 0)
            throw new ArgumentException("Бюджет має бути додатним.");
        Budget = budget;
    }

    public void Add(T item)
    {
        items.Add(item);
        decimal total = GetTotal();
        if (total > Budget)
            OnBudgetExceeded(new BudgetExceededEventArgs<T>(item, total, Budget));
    }

    public decimal GetTotal()
    {
        decimal sum = 0;
        foreach (var item in items)
            sum += item.Amount;
        return sum;
    }

    // Звіт: назва групи -> сума. Без правила усе йде в рядок "Усього".
    public Dictionary<string, decimal> GetReport()
    {
        var report = new Dictionary<string, decimal>();
        foreach (var item in items)
        {
            string key = grouping?.Invoke(item) ?? "Усього";
            report[key] = report.GetValueOrDefault(key) + item.Amount;
        }
        return report;
    }

    public void ForEach(Action<T> action)
    {
        foreach (var item in items)
            action(item);
    }

    public void SetGrouping(Func<T, string>? grouping) => this.grouping = grouping;

    protected virtual void OnBudgetExceeded(BudgetExceededEventArgs<T> e) =>
        BudgetExceeded?.Invoke(this, e);
}

public class Program
{
    private static readonly List<Expense> overBudget = new();
    private static string groupingName = "без групування";

    public static void Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        Console.InputEncoding = Encoding.UTF8;

        var log = new ExpenseLog<Expense>(2000m);

        // Підписник 1 - іменований метод (попередження)
        log.BudgetExceeded += PrintWarning;
        // Підписник 2 - лямбда (запис у список покупок понад бюджет)
        log.BudgetExceeded += (sender, e) => overBudget.Add(e.Item);

        // Початкові дані
        log.Add(new Expense("Їжа", "АТБ", 450m, new DateTime(2026, 11, 3)));
        log.Add(new Expense("Транспорт", "Укрзалізниця", 600m, new DateTime(2026, 11, 15)));
        log.Add(new Expense("Їжа", "Сільпо", 450m, new DateTime(2026, 12, 1)));

        bool running = true;
        while (running)
        {
            Console.WriteLine();
            Console.WriteLine($"=== Облік витрат (бюджет {log.Budget:0.00} грн, витрачено {log.GetTotal():0.00} грн) ===");
            Console.WriteLine("1. Вихід");
            Console.WriteLine("2. Додати витрату");
            Console.WriteLine("3. Показати всі витрати");
            Console.WriteLine("4. Показати звіт");
            Console.WriteLine($"5. Обрати групування (зараз: {groupingName})");
            Console.WriteLine("6. Показати покупки понад бюджет");
            Console.Write("Ваш вибір: ");

            running = Console.ReadLine()?.Trim() switch
            {
                "1" => false,
                "2" => HandleAdd(log),
                "3" => HandleShowAll(log),
                "4" => HandleReport(log),
                "5" => HandleGrouping(log),
                "6" => HandleOverBudget(),
                _ => HandleUnknown()
            };
        }
        Console.WriteLine("До побачення!");
    }

    // Іменований обробник події
    private static void PrintWarning(object? sender, BudgetExceededEventArgs<Expense> e)
    {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine($"[!] Увага: перевищено бюджет! Витрачено {e.Total:0.00} грн із {e.Budget:0.00} грн " +
                          $"(покупка: {e.Item.Category}, {e.Item.Shop}, {e.Item.Amount:0.00} грн).");
        Console.ResetColor();
    }

    private static bool HandleAdd(ExpenseLog<Expense> log)
    {
        string category = ReadNonEmpty("Категорія: ");
        string shop = ReadNonEmpty("Магазин: ");
        decimal amount = ReadDecimal("Сума (грн): ");
        log.Add(new Expense(category, shop, amount, DateTime.Today));
        Console.WriteLine("Витрату додано.");
        return true;
    }

    private static bool HandleShowAll(ExpenseLog<Expense> log)
    {
        if (log.Count == 0)
        {
            Console.WriteLine("Витрат немає.");
            return true;
        }
        Console.WriteLine("Всі витрати:");
        int n = 1;
        log.ForEach(e => Console.WriteLine($"{n++,3}. {e}")); // лямбда в ForEach
        Console.WriteLine($"Разом: {log.GetTotal():0.00} грн");
        return true;
    }

    private static bool HandleReport(ExpenseLog<Expense> log)
    {
        Console.WriteLine($"Звіт ({groupingName}):");
        var report = log.GetReport();
        if (report.Count == 0)
            Console.WriteLine("  Даних немає.");
        foreach (var (group, sum) in report.OrderBy(p => p.Key))
            Console.WriteLine($"  {group}: {sum:0.00} грн");
        return true;
    }

    private static bool HandleGrouping(ExpenseLog<Expense> log)
    {
        Console.WriteLine("0 - без групування");
        Console.WriteLine("1 - за категорією");
        Console.WriteLine("2 - за магазином");
        Console.WriteLine("3 - за місяцем");
        int choice = ReadInt("Ваш вибір: ", 0, 3);

        // Правила групування - лямбди
        Func<Expense, string>? rule = choice switch
        {
            1 => e => e.Category,
            2 => e => e.Shop,
            3 => e => e.Date.ToString("yyyy-MM"),
            _ => null
        };
        groupingName = choice switch
        {
            1 => "за категорією",
            2 => "за магазином",
            3 => "за місяцем",
            _ => "без групування"
        };
        log.SetGrouping(rule);
        Console.WriteLine($"Встановлено групування: {groupingName}.");
        return true;
    }

    private static bool HandleOverBudget()
    {
        if (overBudget.Count == 0)
        {
            Console.WriteLine("Покупок понад бюджет немає.");
            return true;
        }
        Console.WriteLine("Покупки, зроблені понад бюджет:");
        overBudget.ForEach(e => Console.WriteLine($"  {e}")); // лямбда в List.ForEach
        return true;
    }

    private static bool HandleUnknown()
    {
        Console.WriteLine("Невідомий пункт меню.");
        return true;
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

    private static decimal ReadDecimal(string prompt)
    {
        while (true)
        {
            Console.Write(prompt);
            string s = (Console.ReadLine() ?? "").Replace(',', '.');
            if (decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal value) && value > 0)
                return value;
            Console.WriteLine("Введіть додатне число (наприклад, 150.50).");
        }
    }

    private static int ReadInt(string prompt, int min, int max)
    {
        while (true)
        {
            Console.Write(prompt);
            if (int.TryParse(Console.ReadLine(), out int value) && value >= min && value <= max)
                return value;
            Console.WriteLine($"Введіть ціле число від {min} до {max}.");
        }
    }
}
