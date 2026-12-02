using System.Globalization;
using System.Threading.Tasks;
using McFacts.Cli;

// Every surface of this CLI speaks English, including the help and the parse
// errors that System.CommandLine generates from the localized resources.
// Pinning the UI culture keeps those generated strings English instead of
// following whatever language the host OS is set to.
CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

return await CliApplication.RunAsync(args);
