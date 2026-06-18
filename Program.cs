
using CodeSnippets;

// Record struct: value-type equality
var person1 = new Person("Erwin", 31);
var person2 = new Person("Erwin", 31);

var valueTypeComparation = person1 == person2;

Console.WriteLine(valueTypeComparation);

// CancellationToken example
await CancellationTokenExample.RunAsync();

// Primary Constructors example
PrimaryConstructorExample.Run();

// AppSettings Configuration example
AppSettingsExample.Run();

// Yield & Iterator Methods example
await YieldExample.RunAsync();

// Result Pattern example
ResultPatternExample.Run();

// Options Pattern example
OptionsPatternExample.Run();

// DI Service Lifetimes example
ServiceLifetimesExample.Run();
