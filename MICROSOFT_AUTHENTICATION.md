# Microsoft Authentication Setup

KlassRoom signs users in with Microsoft OpenID Connect. Register the application to accept both organizational accounts and personal Microsoft accounts. The default tenant endpoint is `common`.

For local development, Microsoft sign-in is optional and disabled by default. Without credentials, the login buttons open the dashboard for local testing. Production requires an authenticated Microsoft account. To test Microsoft sign-in locally, configure credentials and require sign-in:

```bash
dotnet user-secrets set "Authentication:RequireMicrosoftSignIn" "true"
```

Set it to `false` to restore the development bypass.

## 1. Register the application

In the Microsoft Entra admin center:

1. Open **App registrations** and select **New registration**.
2. Choose **Accounts in any organizational directory and personal Microsoft accounts**.
3. Under **Redirect URI**, choose **Web** and add:
   - `https://localhost:7165/signin-oidc` for local development.
   - `https://YOUR-PRODUCTION-HOST/signin-oidc` for the deployed app.
4. Register the application and copy its **Application (client) ID**.
5. Under **Certificates & secrets**, create a client secret and copy its **Value**. The value is only shown once.

The app requests only the standard `openid`, `profile`, and `email` scopes; it does not need Microsoft Graph permissions.

## 2. Configure local development

From the project directory, save the client ID and secret using .NET user-secrets. Replace the placeholders; never commit the secret or put it in `appsettings.json`.

```bash
dotnet user-secrets set "Authentication:Microsoft:ClientId" "YOUR-APPLICATION-CLIENT-ID"
dotnet user-secrets set "Authentication:Microsoft:ClientSecret" "YOUR-CLIENT-SECRET-VALUE"
dotnet user-secrets set "Authentication:Microsoft:TenantId" "common"
dotnet user-secrets set "Authentication:RequireMicrosoftSignIn" "true"
dotnet run --launch-profile https
```

Both login and signup buttons use the same Microsoft flow. A successful first sign-in creates the app's authentication session; KlassRoom does not create a separate password or local user account.

The dashboard, profile page, reservations API, and SignalR hub require an authenticated session when sign-in is enabled. The **Sign out** button ends the KlassRoom session; the browser may still have an active Microsoft session.

## 3. Configure a deployment

Add these environment variables to the hosting provider's secret/environment settings:

- `Authentication__Microsoft__ClientId`
- `Authentication__Microsoft__ClientSecret`
- `Authentication__Microsoft__TenantId` with value `common`
- `Authentication__RequireMicrosoftSignIn` with value `true`

Add the deployed site's exact HTTPS callback URL (`https://YOUR-PRODUCTION-HOST/signin-oidc`) to the app registration's **Web** redirect URIs. Never publish or reuse a local client secret in source control.

If Microsoft credentials are missing, the app still starts. When sign-in is required, the login page displays a setup message instead of attempting an invalid sign-in.
