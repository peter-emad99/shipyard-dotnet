// Dev-server proxy: the SPA and the API share one origin (http://localhost:4280), so the session cookie and the
// XSRF-TOKEN cookie just work, with no CORS (Laravel: Sanctum's "stateful" SPA setup).
// Under Aspire the API address arrives as services__api__http__0; on its own it defaults to :5280.
const target = process.env['services__api__http__0'] || process.env['API_URL'] || 'http://localhost:5280';

module.exports = ['/api', '/hubs', '/hangfire', '/storage', '/scalar', '/openapi', '/up'].reduce((config, path) => {
  config[path] = { target, secure: false, changeOrigin: false, ws: path === '/hubs' };
  return config;
}, {});
