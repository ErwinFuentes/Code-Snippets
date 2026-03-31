namespace CodeSnippets;

// --- Traditional approach: constructor + private fields ---
public class OrderServiceTraditional
{
    private readonly IOrderRepository _orderRepository;
    private readonly ILogger _logger;

    public OrderServiceTraditional(IOrderRepository orderRepository, ILogger logger)
    {
        _orderRepository = orderRepository;
        _logger = logger;
    }

    public void Place(Order order)
    {
        _logger.Log($"Placing order {order.Id}...");
        _orderRepository.Save(order);
    }
}

// --- Primary constructor: same behavior, less boilerplate ---
public class OrderService(IOrderRepository orderRepository, ILogger logger)
{
    public void Place(Order order)
    {
        logger.Log($"Placing order {order.Id}...");
        orderRepository.Save(order);
    }
}

// --- Primary constructor with validation and derived state ---
public class Discount(decimal percentage)
{
    public decimal Percentage { get; } = percentage is < 0 or > 100
        ? throw new ArgumentOutOfRangeException(nameof(percentage))
        : percentage;

    public decimal Multiplier { get; } = 1 - percentage / 100;
}

// --- Primary constructor with inheritance ---
public class Animal(string name)
{
    public string Name => name;
}

public class Dog(string name, string breed) : Animal(name)
{
    public string Breed => breed;

    public override string ToString() => $"{Name} ({Breed})";
}

// --- Minimal interfaces & types to make the examples compile ---
public interface IOrderRepository
{
    void Save(Order order);
}

public interface ILogger
{
    void Log(string message);
}

public record Order(int Id, string Product, int Quantity);

// --- Simple in-memory implementations for the demo ---
public class ConsoleLogger : ILogger
{
    public void Log(string message) => Console.WriteLine($"[LOG] {message}");
}

public class InMemoryOrderRepository : IOrderRepository
{
    private readonly List<Order> _orders = [];

    public void Save(Order order)
    {
        _orders.Add(order);
        Console.WriteLine($"Order {order.Id} saved. Total orders: {_orders.Count}");
    }
}

// --- Demo runner ---
public static class PrimaryConstructorExample
{
    public static void Run()
    {
        Console.WriteLine("=== Primary Constructors in C# ===\n");

        // 1. Traditional vs Primary constructor — same result, less ceremony
        Console.WriteLine("-- Traditional constructor --");
        var traditionalService = new OrderServiceTraditional(new InMemoryOrderRepository(), new ConsoleLogger());
        traditionalService.Place(new Order(1, "Keyboard", 2));

        Console.WriteLine("\n-- Primary constructor --");
        var service = new OrderService(new InMemoryOrderRepository(), new ConsoleLogger());
        service.Place(new Order(2, "Monitor", 1));

        // 2. Validation inside a primary constructor
        Console.WriteLine("\n-- Validation with primary constructor --");
        var discount = new Discount(15);
        Console.WriteLine($"Discount: {discount.Percentage}% (multiplier: {discount.Multiplier})");

        try
        {
            _ = new Discount(150); // out of range
        }
        catch (ArgumentOutOfRangeException ex)
        {
            Console.WriteLine($"Validation caught: {ex.ParamName} out of range");
        }

        // 3. Inheritance with primary constructors
        Console.WriteLine("\n-- Inheritance with primary constructors --");
        var dog = new Dog("Rex", "German Shepherd");
        Console.WriteLine(dog);
    }
}
