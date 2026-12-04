using Swashbuckle.AspNetCore.SwaggerUI;

namespace TournamentManager.Api.Features.System;

internal static class DevelopmentDocumentation
{
    public static void Configure(SwaggerUIOptions options)
    {
        options.DocumentTitle = "Tournament Manager · API local";
        options.SwaggerEndpoint("../openapi/v1.json", "Tournament Manager v1");
        options.EnableValidator(null);
        // Swagger's parser rebuilds a regular Function; return a promise from its body.
        options.UseRequestInterceptor("""
            function (request) {
                return (async () => {
                const target = new URL(request.url, window.location.href);
                if (target.origin !== window.location.origin) {
                    throw new Error('Swagger local solo permite llamadas al mismo origen.');
                }
                request.credentials = 'same-origin';
                const method = (request.method || 'GET').toUpperCase();
                if (!['GET', 'HEAD', 'OPTIONS'].includes(method)) {
                    const response = await fetch(new URL('../api/auth/csrf', window.location.href), {
                        credentials: 'same-origin', cache: 'no-store'
                    });
                    if (!response.ok) throw new Error('No se pudo obtener el token CSRF.');
                    const body = await response.json();
                    if (!body.token) throw new Error('La respuesta CSRF no contiene un token.');
                    request.headers = request.headers || {};
                    request.headers['X-CSRF-TOKEN'] = body.token;
                }
                return request;
                })();
            }
            """);
    }
}
