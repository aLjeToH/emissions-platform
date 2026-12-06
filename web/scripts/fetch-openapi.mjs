// Downloads the OpenAPI document of a running API into web/openapi.json.
// Usage: npm run api:fetch            (API at http://localhost:8080, e.g. docker compose)
//        API_URL=http://localhost:5169 npm run api:fetch
// Then:  npm run api:types            (regenerates src/api/schema.d.ts)
import { writeFile } from 'node:fs/promises';

const base = process.env.API_URL ?? 'http://localhost:8080';
const response = await fetch(`${base}/swagger/v1/swagger.json`);
if (!response.ok) {
  throw new Error(`GET ${base}/swagger/v1/swagger.json -> ${response.status}`);
}

const document = await response.json();
await writeFile(new URL('../openapi.json', import.meta.url), JSON.stringify(document, null, 2) + '\n');
console.log(`openapi.json updated from ${base} (${Object.keys(document.paths).length} paths)`);
