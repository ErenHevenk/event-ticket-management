// Production configuration. The build swaps this file in; see angular.json fileReplacements.
export const environment = {
  production: true,

  /**
   * Same origin in production: the built frontend is served next to the API, so a relative
   * path avoids both a CORS round trip and a hard-coded hostname.
   */
  apiBaseUrl: '',
  hubUrl: '/hubs/events',
};
