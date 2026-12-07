using System.Globalization;
using System.Text;

// Власне виключення: недостатньо коштів для зняття
class InsufficientFundsException : Exception
{
    public InsufficientFundsException() { }
    public InsufficientFundsException(string message) : base(message) { }
    public InsufficientFundsException(string message, Exception inner) : base(message, inner) { }
}

// Базовий клас банківського рахунку
abstract class BankAccount : IComparable<BankAccount>
{
    private string owner = "";
    private double balance;

    public string Owner
    {
        get => owner;
        set
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("Ім'я власника не може бути порожнім.");
            owner = value.Trim();
        }
    }

    public double Balance
    {
        get => balance;
        protected set => balance = Math.Round(value, 2);   // гроші — з точністю до копійки
    }

    public abstract string TypeName { get; }

    protected BankAccount(string owner, double initialBalance)
    {
        if (initialBalance < 0)
            throw new ArgumentException("Початковий баланс не може бути від'ємним.");
        Owner = owner;
        Balance = initialBalance;
    }

    // Поповнення спільне для всіх типів рахунків
    public void Deposit(double amount)
    {
        CheckAmount(amount);
        Balance += amount;
    }

    // Базове правило: не можна зняти більше, ніж є на рахунку
    public virtual void Withdraw(double amount)
    {
        CheckAmount(amount);
        if (amount > Balance)
            throw new InsufficientFundsException(
                $"Недостатньо коштів: баланс {Balance:F2}, запит {amount:F2}.");
        Balance -= amount;
    }

    protected static void CheckAmount(double amount)
    {
        if (amount <= 0)
            throw new ArgumentException("Сума має бути більшою за нуль.");
    }

    public virtual string GetInfo() => $"{TypeName,-11} | {Owner,-18} | баланс: {Balance,10:F2}";

    // Природний порядок — за зростанням балансу
    public int CompareTo(BankAccount? other) =>
        other is null ? 1 : Balance.CompareTo(other.Balance);
}

// Ощадний рахунок: баланс не може стати меншим за MinimumBalance
class SavingsAccount : BankAccount
{
    private double minimumBalance;

    public double MinimumBalance
    {
        get => minimumBalance;
        set
        {
            if (value < 0)
                throw new ArgumentException("Мінімальний залишок не може бути від'ємним.");
            minimumBalance = value;
        }
    }

    public override string TypeName => "Ощадний";

    public SavingsAccount(string owner, double initialBalance, double minimumBalance)
        : base(owner, initialBalance)
    {
        MinimumBalance = minimumBalance;
        if (initialBalance < minimumBalance)
            throw new ArgumentException("Початковий баланс менший за мінімальний залишок.");
    }

    public override void Withdraw(double amount)
    {
        CheckAmount(amount);
        double after = Math.Round(Balance - amount, 2);
        if (after < MinimumBalance)   // рівно MinimumBalance — дозволено
            throw new InsufficientFundsException(
                $"Ощадний рахунок: після зняття залишиться {after:F2}, " +
                $"а мінімальний залишок {MinimumBalance:F2}.");
        base.Withdraw(amount);
    }

    public override string GetInfo() => base.GetInfo() + $" | мін. залишок: {MinimumBalance:F2}";
}

// Поточний рахунок: можна піти в мінус у межах OverdraftLimit
class CheckingAccount : BankAccount
{
    private double overdraftLimit;

    public double OverdraftLimit
    {
        get => overdraftLimit;
        set
        {
            if (value < 0)
                throw new ArgumentException("Ліміт овердрафту не може бути від'ємним.");
            overdraftLimit = value;
        }
    }

    public override string TypeName => "Поточний";

    public CheckingAccount(string owner, double initialBalance, double overdraftLimit)
        : base(owner, initialBalance)
    {
        OverdraftLimit = overdraftLimit;
    }

    public override void Withdraw(double amount)
    {
        CheckAmount(amount);
        double after = Math.Round(Balance - amount, 2);
        if (after < -OverdraftLimit)   // рівно -OverdraftLimit — дозволено
            throw new InsufficientFundsException(
                $"Поточний рахунок: після зняття баланс буде {after:F2}, " +
                $"а ліміт овердрафту {OverdraftLimit:F2}.");
        Balance = after;
    }

    public override string GetInfo() => base.GetInfo() + $" | овердрафт: {OverdraftLimit:F2}";
}

class Program
{
    static List<BankAccount> accounts = new List<BankAccount>
    {
        new SavingsAccount("Іваненко Олена", 5000, 1000),
        new CheckingAccount("Петренко Андрій", 1200, 500),
        new SavingsAccount("Коваль Марія", 15000, 2000),
        new CheckingAccount("Бондар Сергій", 300, 1000),
    };

    static void Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        Console.InputEncoding = Encoding.UTF8;

        bool isRunning = true;
        while (isRunning)
        {
            Console.WriteLine("\n=== Банківські рахунки ===");
            Console.WriteLine("1. Вихід");
            Console.WriteLine("2. Додати рахунок");
            Console.WriteLine("3. Поповнити рахунок");
            Console.WriteLine("4. Зняти кошти");
            Console.WriteLine("5. Показати всі рахунки (за спаданням балансу)");

            int choice = ReadInt("Ваш вибір: ", 1, 5);

            isRunning = choice switch
            {
                1 => false,
                2 => HandleAdd(),
                3 => HandleDeposit(),
                4 => HandleWithdraw(),
                5 => HandleShow(),
                _ => true
            };
        }
        Console.WriteLine("Роботу завершено");
    }

    static bool HandleAdd()
    {
        Console.WriteLine("Тип рахунку: 1 — ощадний, 2 — поточний");
        int type = ReadInt("Тип: ", 1, 2);
        string owner = ReadString("Власник: ");
        double balance = ReadDouble("Початковий баланс: ");

        try
        {
            BankAccount account;
            if (type == 1)
            {
                double min = ReadDouble("Мінімальний залишок: ");
                account = new SavingsAccount(owner, balance, min);
            }
            else
            {
                double limit = ReadDouble("Ліміт овердрафту: ");
                account = new CheckingAccount(owner, balance, limit);
            }
            accounts.Add(account);
            Console.WriteLine("Рахунок додано: " + account.GetInfo());
        }
        catch (ArgumentException ex)
        {
            Console.WriteLine("Помилка: " + ex.Message);
        }
        return true;
    }

    static bool HandleDeposit()
    {
        BankAccount? account = ChooseAccount();
        if (account == null)
            return true;

        double amount = ReadDouble("Сума поповнення: ");
        try
        {
            account.Deposit(amount);
            Console.WriteLine($"Рахунок поповнено. Новий баланс: {account.Balance:F2}");
        }
        catch (ArgumentException ex)
        {
            Console.WriteLine("Помилка: " + ex.Message);
        }
        return true;
    }

    static bool HandleWithdraw()
    {
        BankAccount? account = ChooseAccount();
        if (account == null)
            return true;

        double amount = ReadDouble("Сума зняття: ");
        try
        {
            account.Withdraw(amount);   // поліморфний виклик: правило залежить від типу рахунку
            Console.WriteLine("Кошти знято.");
        }
        catch (InsufficientFundsException ex)
        {
            Console.WriteLine("Відмовлено: " + ex.Message);
        }
        catch (ArgumentException ex)
        {
            Console.WriteLine("Помилка: " + ex.Message);
        }
        finally
        {
            Console.WriteLine($"Поточний баланс: {account.Balance:F2}");
        }
        return true;
    }

    static bool HandleShow()
    {
        if (accounts.Count == 0)
        {
            Console.WriteLine("Рахунків ще немає.");
            return true;
        }

        List<BankAccount> sorted = new List<BankAccount>(accounts);
        sorted.Sort((a, b) => b.CompareTo(a));   // за спаданням балансу

        Console.WriteLine("\n--- Рахунки ---");
        foreach (BankAccount account in sorted)
            Console.WriteLine(account.GetInfo());   // поліморфний виклик GetInfo
        return true;
    }

    static BankAccount? ChooseAccount()
    {
        if (accounts.Count == 0)
        {
            Console.WriteLine("Рахунків ще немає.");
            return null;
        }

        for (int i = 0; i < accounts.Count; i++)
            Console.WriteLine($"{i + 1}. {accounts[i].GetInfo()}");

        int index = ReadInt("Номер рахунку: ", 1, accounts.Count);
        return accounts[index - 1];
    }

    static int ReadInt(string prompt, int min, int max)
    {
        while (true)
        {
            Console.Write(prompt);
            if (int.TryParse(Console.ReadLine(), out int value) && value >= min && value <= max)
                return value;
            Console.WriteLine($"Помилка: введіть ціле число від {min} до {max}.");
        }
    }

    static double ReadDouble(string prompt)
    {
        while (true)
        {
            Console.Write(prompt);
            string input = (Console.ReadLine() ?? "").Replace(',', '.');
            if (double.TryParse(input, NumberStyles.Float,
                    CultureInfo.InvariantCulture, out double value)
                && double.IsFinite(value))
                return value;
            Console.WriteLine("Помилка: введіть число (наприклад, 250 або 99.50).");
        }
    }

    static string ReadString(string prompt)
    {
        while (true)
        {
            Console.Write(prompt);
            string input = Console.ReadLine() ?? "";
            if (!string.IsNullOrWhiteSpace(input))
                return input.Trim();
            Console.WriteLine("Помилка: рядок не може бути порожнім.");
        }
    }
}
