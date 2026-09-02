/**
 * A stand-in for the assist provider.
 *
 * The assist endpoints are built so that a provider which is slow, angry or absent costs the
 * organizer nothing but a note on the screen. That claim is only worth as much as the last
 * time somebody watched it happen, and it cannot be watched against the real provider: a key
 * costs money, and Gemini will not return a 429 on request.
 *
 * So point the API at this instead. It speaks the shape of the generateContent endpoint and
 * answers however you tell it to.
 *
 *   node tools/ai-stub.mjs                       # listens on 5099
 *   curl -X POST localhost:5099/__mode -d hang   # switch behaviour, no restart needed
 *
 * Then run the API against it, with a key that does not have to be real - the point is only
 * to get past `AiOptions.IsConfigured` so the Gemini client is the registered IAiService:
 *
 *   $env:Ai__ApiKey = 'stub-key'
 *   $env:Ai__BaseUrl = 'http://127.0.0.1:5099/'
 *   dotnet run --project src/EventTicket.API
 *
 * Environment variables rather than user-secrets on purpose: they last exactly as long as the
 * shell, so there is no stub key left behind to confuse the next person.
 *
 * See docs/TESTING.md for what each mode should produce.
 */
import { createServer } from 'node:http';

const PORT = Number(process.env.AI_STUB_PORT ?? 5099);
const MODES = ['ok', 'hang', 'error500', 'rate429', 'empty', 'blocked', 'garbage'];

let mode = process.env.AI_STUB_MODE ?? 'ok';

/** Responses held open by `hang`, so they can be destroyed on the way out. */
const held = new Set();

const server = createServer((request, response) => {
  let body = '';
  request.on('data', (chunk) => (body += chunk));
  request.on('end', () => {
    if (request.url === '/__mode') {
      const wanted = body.trim();

      if (!MODES.includes(wanted)) {
        response.writeHead(400).end(`unknown mode "${wanted}". one of: ${MODES.join(', ')}`);
        return;
      }

      mode = wanted;
      console.log(`[ai-stub] mode -> ${mode}`);
      response.writeHead(200).end(`mode=${mode}`);
      return;
    }

    console.log(`[ai-stub] ${request.method} ${request.url} (${body.length} bytes) mode=${mode}`);

    const json = (status, payload) => {
      response.writeHead(status, { 'content-type': 'application/json' });
      response.end(JSON.stringify(payload));
    };

    switch (mode) {
      case 'hang':
        // Never answer. The attempt deadline has to be the thing that ends this, which is
        // the only way to see whether the deadline is actually wired up.
        held.add(response);
        return;

      case 'error500':
        return json(500, { error: { code: 500, message: 'Stub: internal error.' } });

      case 'rate429':
        return json(429, { error: { code: 429, message: 'Stub: quota exceeded.' } });

      case 'empty':
        // A 200 carrying no candidates. Not the same thing as a failure, and the screen is
        // supposed to say something different for it.
        return json(200, { candidates: [] });

      case 'blocked':
        return json(200, { promptFeedback: { blockReason: 'SAFETY' } });

      case 'garbage':
        // Content-Type says JSON and the body is not. Deserialization has to fail somewhere
        // that turns it into a failed assist rather than a 500 from our own API.
        response.writeHead(200, { 'content-type': 'application/json' });
        return response.end('this is not json');

      default:
        return json(200, {
          candidates: [
            {
              content: {
                parts: [{ text: 'A stubbed draft, produced by the local stand-in provider.' }],
              },
            },
          ],
        });
    }
  });
});

server.listen(PORT, '127.0.0.1', () => {
  console.log(`[ai-stub] listening on ${PORT}, mode=${mode}`);
  console.log(`[ai-stub] modes: ${MODES.join(', ')}`);
});

for (const signal of ['SIGINT', 'SIGTERM']) {
  process.on(signal, () => {
    held.forEach((response) => response.destroy());
    server.close(() => process.exit(0));
  });
}
