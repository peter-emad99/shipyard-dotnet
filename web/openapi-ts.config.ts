import { defineConfig } from '@hey-api/openapi-ts';

// Regenerate with `npm run api:generate` after changing endpoints. `dotnet build` of Shipyard.Api writes
// openapi/shipyard.json, so the client always matches the C# request/response records.
export default defineConfig({
  input: './openapi/shipyard.json',
  output: { path: './src/app/core/api/generated', postProcess: ['prettier'] },
  plugins: [
    '@hey-api/client-angular',
    '@hey-api/typescript',
    '@hey-api/sdk',
    { name: '@angular/common', httpRequests: true, httpResources: true },
  ],
});
