
class Program
{
    const int MaxAttempts = 10;
    static List<int> results = new List<int>();
    static Random random = new Random();
    static void Main()
    {
        bool isRunning = true;
        while(isRunning)
        {
            Console.WriteLine("\n=== Меню ===");
            Console.WriteLine("1. Вихід");
            Console.WriteLine("2. Нова гра");
            Console.WriteLine("3. Показати результати");
        
            int choice = ReadInt("Ваш вибір:", 1, 3);

            isRunning = choice switch
            {
                1 => false,
                2 => StartNewGame(),
                3 => ShowResults(),
                _ => true
            };
        }
        Console.WriteLine("Роботу завершено");
    }

    static bool StartNewGame()
    {
        int attempts = PlayGame(MaxAttempts);
        if (attempts > 0)
            results.Add(attempts);
            return true;
    }
        static int PlayGame(int MaxAttempts)
        {

            int secret = random.Next(1, 1001);
            
            for(int attempts = 1; attempts <= MaxAttempts; attempts++)
            {
                int guess = ReadInt($"Спроба {attempts}:", 1, 1000);
                if(guess == secret)
                {
                 Console.WriteLine("Вгадав");   
                 return attempts;
                }
                else if (guess < secret)
                {
                 Console.WriteLine($"Число більше. Залишилось спроб: {MaxAttempts - attempts}");
                }
                else
                {
                Console.WriteLine($"Число менше. Залишилось спроб: {MaxAttempts - attempts}");
                }
            }
            Console.WriteLine($"Спроби закінчились! Загадане число: {secret}");
            return -1;
        }
    
        static bool ShowResults()
        {
            if(results.Count == 0)
        {
            Console.WriteLine("Ще немає вигранної партії");
            return true;
        }
        Console.WriteLine($"Виграно партій: {results.Count}");
        Console.WriteLine($"Найкращий результат: {FindMin(results)} спроб");
        Console.WriteLine($"Середня кількість спроб: {FindAverage(results):F2}");
        return true;
        }

    static int FindMin(List<int> values)
        {
            int min = values[0];
            foreach (int v in values)
            {
                if (v < min)
                    min = v;
            }
            return min;
        }

        static double FindAverage(List<int> values)
        {
            int sum = 0;
            foreach (int v in values)
                sum += v;
            return (double)sum / values.Count;
        }

        static int ReadInt(string prompt, int min, int max)
            {
                while (true)
                {
                    Console.Write(prompt);
                    string? input = Console.ReadLine(); 
                    if (int.TryParse(input, out int value))
                    {
                        if(value >= min && value <= max )
                        return value;
                    }
                    Console.WriteLine($"Помилка. ВВедіть ціле числов від {min} {max}");
                }
            }
        }

