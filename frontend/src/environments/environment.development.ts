// Development configuration, used by `npm start`.
export const environment = {
  production: false,

  // The API as launched by `dotnet run --project src/EventTicket.API`.
  apiBaseUrl: 'http://localhost:5080',
  hubUrl: 'http://localhost:5080/hubs/events',
};
