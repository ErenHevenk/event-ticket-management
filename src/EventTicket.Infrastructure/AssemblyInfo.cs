using System.Runtime.CompilerServices;

// The prompt factory is internal on purpose - nothing outside Infrastructure should be able
// to compose a provider prompt. The test project is the one exception, because the rule that
// the wording is built in the backend is worth asserting rather than assuming.
[assembly: InternalsVisibleTo("EventTicket.Tests")]
