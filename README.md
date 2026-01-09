# Identity Server Demo

This repository provides a demo identity server `Moryx.Identity.IdentityServer` that reference the `Moryx.Identity.AccessManagement` package and a demo application `StartProject.Asp` that relies on this server for authentication.

- The `Moryx.Identity.IdentityServer` project provides an example for an MORYX Access Management server application. 
It can be started to run the server locally under [identity.dev.localhost](https://identity.dev.localhost:5001)
- The `StartProject.Asp` project provides an example on how to integrate an IAM server connection to any Asp.Net application. 
Refer to the `Startup.cs` for the code that is also given in the snippets in the [Access Management](https://github.com/PHOENIXCONTACT/MORYX-Framework/tree/future/docs/articles/moryx-accessmanagement/index.md#further-reading) repository.

## Initial setup of the local development environment

1. Setup host mappings on your system. For that, add the following two lines to your hosts file under __C:\Windows\System32\drivers\etc\hosts__
```
127.0.0.1 identity.dev.localhost
127.0.0.1 app.dev.localhost
```
>Important: The line-endings in the file need to be (LF) for the .Net `HttpClient` to use them propperly
2. Trust the provided self-signed certificate. For that, 
	1. Open the `certmgr` application	
	2. Select the __Trusted Root Certification Authorities__
	3. Select __Action -> All Tasks -> Import...__
	4. Select __Next -> Browse__ 
	5. Find the [localhost.crt](./localhost.crt) file and click __Next -> Next -> Finish__
3. (Optional) Adjust `appsettings.json` in both applications according to your database configuration
4. Build and run `Moryx.Identity.IdentityServer` and `StartProject.Asp` (or your own application that should interact with the IAM server)

> Note: The default seeding of the `Moryx.Identity.IdentityServer` configures the following SuperAdmin. *Change* it for your production environments!
User: `admin`  
Password: `Admin1!`  
Global Role: SuperAdmin

## How to customize the dev domains for the IdentityServer setup

> Background Information
> - The MORYX Access Management provides the authentication token via a cookie thta is configured to be Secure and HttpOnly
> - Cookies (if configured accordingly) are shared between subdomains with propper ssl encryptions, not on localhost however
> - The dotnet dev-certs tool does only allow self-signed certificates for localhost, not for any other (sub-)domains

In order to modify the domains `identity.dev.localhost` and `app.dev.localhost` in your local environment you have to 
1. Create or modify a configuration file similar to [localhost.conf](./localhost.conf)
2. Run the following command in the **Git Bash** (it comes with OpenSSL preinstalled)  
`openssl req -x509 -nodes -days 365 -newkey rsa:2048 -keyout localhost.key -out localhost.crt -config localhost.conf`
3. Convert the certificate to PFX format:
`winpty openssl pkcs12 -export -out localhost.pfx -inkey localhost.key -in localhost.crt`
4. Replace the paths to the certificate in the `appsettings.json` files in both applications
5. Follow the [Initial setup of the local development environment](#Initial-setup-of-the-local-development-environment)

## Checkout the MORYX AccessManagement API
Once the application is started with the seed, the api is described in [Swagger](https://identity.dev.localhost:5001/swagger) and can be downloaded as an OpenApi spec.

## Configure EntraID / AzureAd integration

### How to integrate in your Identity Server app

You need the Microsoft identity packages. Make sure that these packages are installed.

```diff
  <ItemGroup>
    <!-- Asp.Net Core dependencies -->
    <PackageReference Include="Microsoft.AspNetCore.Identity.UI" />
    <PackageReference Include="Microsoft.AspNetCore.Mvc.Razor.RuntimeCompilation" />
    <PackageReference Include="Microsoft.EntityFrameworkCore.Tools" />
+   <PackageReference Include="Microsoft.Identity.Web" />
+   <PackageReference Include="Microsoft.Identity.Web.DownstreamApi" />
+   <PackageReference Include="Microsoft.Identity.Web.UI" />
    ...
  </ItemGroup>
```
Use the following code snipped in you **Program.cs** to get started:

```C#
...
const string entraIdConfigName = "EntraId";
const string downstreamApiConfigName = "DownstreamApi";
if (builder.Configuration.GetSection(entraIdConfigName).Exists())
{
    IEnumerable<string> initialScopes = builder.Configuration["DownstreamApi:Scopes"]?.Split(' ');

    // If you want to use the OpenIdConnect scheme more than once, you have to specify here a custom name (e.g. "MicrosoftSingleSignOn") and use it in the controller where you want to use it for authentication
    builder.Services.AddMicrosoftIdentityWebAppAuthentication(builder.Configuration, entraIdConfigName,
            OpenIdConnectDefaults.AuthenticationScheme)
        .EnableTokenAcquisitionToCallDownstreamApi(initialScopes)
        .AddDownstreamApi("DownstreamApi", builder.Configuration.GetSection(downstreamApiConfigName))
        .AddInMemoryTokenCaches();
}

...

builder.Services.AddRazorPages()
    .AddMicrosoftIdentityUI();
...
```
In addition the following entries in the appsettings.json must be configured:

```JSON
...
  "EntraId": {
    "Instance": "https://login.microsoftonline.com/",
    "TenantId": "YOUR-TENNANT-ID",
    "ClientId": "YOUR-CLIENT-ID",
    "ClientSecret": "YOUR-CLIENT-SECRET",
    "CallbackPath": "/signin-oidc"
  },
  "DownstreamApi": {
    "BaseUrl": "https://graph.microsoft.com/v1.0/",
    "AcquireTokenOptions": {
      "AuthenticationOptionsName": "OpenIdConnect"
    },
    "RelativePath": "me",
    "Scopes": [
      "User.Read"
    ]
  }
...
```

### How it works in the background
1. The access management system requests an authorization code and delegates a private dialogue with the user to the Microsoft identity platform. If the dialogue ends successfully, the web app receives an authorization code at its redirect URI.
2. Afterwards, the access management system requests an access token for the API by redeeming the authorization code.
3. In the specific case of the single-sign-on endpoint of the access management system, the user is checked against the database and created if they do not already exist. Otherwise, the user information is updated by the leading system (EntraID).
4. Finally, the default login via cookie authentication is performed. From that point on, the access management system is responsible for the permissions and roles assigned to the user.

For more detailled information visit https://learn.microsoft.com/en-us/entra/identity-platform/scenario-web-app-call-api-app-configuration?tabs=aspnetcore