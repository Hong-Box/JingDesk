using System;
using System.Linq;
using System.Reflection;
class CheckBinary {
 static int Main(string[] a){var asm=Assembly.LoadFrom(a[0]);var types=asm.GetTypes();if(types.Any(x=>x.Name.StartsWith("Weather")))return 1;Console.WriteLine("PASS release binary "+types.Length+" types, no weather types");return 0;}
}