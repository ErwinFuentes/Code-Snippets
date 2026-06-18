namespace CodeSnippets;

// --- A lightweight, reusable error value ---
// A readonly record struct gives us value equality and zero heap allocation.
public readonly record struct Error(string Code, string Message)
{
    public static readonly Error None = new(string.Empty, string.Empty);
}

// --- The Result type: model success OR failure without throwing ---
// Exceptions are for *exceptional* situations. Expected, recoverable outcomes
// (validation failures, "not found", business-rule violations) are better
// returned as data the caller is forced to handle.
public class Result<T>
{
    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public T? Value { get; }
    public Error Error { get; }

    private Result(T value)
    {
        IsSuccess = true;
        Value = value;
        Error = Error.None;
    }

    private Result(Error error)
    {
        IsSuccess = false;
        Value = default;
        Error = error;
    }

    public static Result<T> Success(T value) => new(value);
    public static Result<T> Failure(Error error) => new(error);

    // Implicit conversions let callers write `return value;` or `return error;`
    // directly — no ceremony, no `Result<T>.Success(...)` boilerplate.
    public static implicit operator Result<T>(T value) => Success(value);
    public static implicit operator Result<T>(Error error) => Failure(error);

    // Match forces the caller to handle BOTH outcomes — you can't accidentally
    // read Value without considering failure.
    public TOut Match<TOut>(Func<T, TOut> onSuccess, Func<Error, TOut> onFailure) =>
        IsSuccess ? onSuccess(Value!) : onFailure(Error);

    // Bind enables railway-oriented composition: chain operations that each
    // might fail, and the first failure short-circuits the rest.
    public Result<TOut> Bind<TOut>(Func<T, Result<TOut>> next) =>
        IsSuccess ? next(Value!) : Result<TOut>.Failure(Error);
}

// --- A small domain to exercise the pattern ---
public record Customer(string Email, int Age);

public static class CustomerService
{
    // Notice: no exceptions. Every failure is an Error the caller must handle.
    public static Result<Customer> Register(string email, int age)
    {
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
            return new Error("Customer.InvalidEmail", $"'{email}' is not a valid email address.");

        if (age < 18)
            return new Error("Customer.Underage", "Customer must be at least 18 years old.");

        return new Customer(email, age);
    }

    // A second step that can also fail — used to demonstrate chaining with Bind.
    public static Result<string> AssignLoyaltyTier(Customer customer)
    {
        if (customer.Age >= 65)
            return "Senior";
        if (customer.Age >= 18)
            return "Standard";

        return new Error("Customer.NoTier", "No loyalty tier available.");
    }
}

public static class ResultPatternExample
{
    public static void Run()
    {
        Console.WriteLine("\n=== Result Pattern in C# ===\n");

        // 1. A successful operation
        Console.WriteLine("-- Success case --");
        PrintRegistration("erwin@example.com", 31);

        // 2. Failure cases — returned as data, never thrown
        Console.WriteLine("\n-- Failure cases --");
        PrintRegistration("not-an-email", 31);
        PrintRegistration("kid@example.com", 12);

        // 3. Match: handle both branches in one expression
        Console.WriteLine("\n-- Match: exhaustive handling --");
        var result = CustomerService.Register("ada@example.com", 36);
        var message = result.Match(
            onSuccess: customer => $"Welcome, {customer.Email}!",
            onFailure: error => $"Registration rejected ({error.Code}): {error.Message}");
        Console.WriteLine($"  {message}");

        // 4. Bind: chain operations; the first failure short-circuits the rest
        Console.WriteLine("\n-- Bind: railway-oriented composition --");
        var tier = CustomerService.Register("grace@example.com", 70)
            .Bind(CustomerService.AssignLoyaltyTier);
        Console.WriteLine($"  Tier lookup: {tier.Match(t => t, e => e.Message)}");

        var brokenChain = CustomerService.Register("bad-email", 70)
            .Bind(CustomerService.AssignLoyaltyTier);
        Console.WriteLine($"  Broken chain stops at first error: {brokenChain.Error.Code}");
    }

    private static void PrintRegistration(string email, int age)
    {
        var result = CustomerService.Register(email, age);

        if (result.IsSuccess)
            Console.WriteLine($"  OK: registered {result.Value!.Email} (age {result.Value.Age})");
        else
            Console.WriteLine($"  FAIL [{result.Error.Code}]: {result.Error.Message}");
    }
}
