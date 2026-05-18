(function () {
  const patLoginPath = "/auth/pat-login";
  const bearerScheme = "Bearer";
  const originalFetch = window.fetch;

  if (typeof originalFetch !== "function") {
    return;
  }

  window.fetch = function () {
    return originalFetch.apply(this, arguments).then(function (response) {
      try {
        const request = arguments.length > 0 ? arguments[0] : null;
        const requestUrl = typeof request === "string"
            ? request
            : request && typeof request.url === "string"
                ? request.url
                : response && typeof response.url === "string"
                    ? response.url
                    : "";

        const isPatLogin = requestUrl.indexOf(patLoginPath) >= 0;
        if (!isPatLogin || !response || !response.ok) {
          return response;
        }

        response.clone().json().then(function (payload) {
          const accessToken = payload && typeof payload.accessToken === "string"
              ? payload.accessToken.trim()
              : "";

          if (accessToken.length > 0 && window.ui && typeof window.ui.preauthorizeApiKey === "function") {
            window.ui.preauthorizeApiKey(bearerScheme, accessToken);
          }
        }).catch(function () {
        });
      } catch (error) {
        console.warn("Unable to preauthorize bearer token from PAT login response.", error);
      }

      return response;
    });
  };
})();
