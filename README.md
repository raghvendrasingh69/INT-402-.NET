# Smart Travel Planner

Smart Travel Planner is an ASP.NET Core MVC web application that helps users plan trips, discover destinations, estimate travel budgets, build itineraries, and manage bookings.

**Live application:** https://smart-travel-planner-p0ju.onrender.com

## Features

- ASP.NET Core Identity registration and login
- Budget-based trip planning
- Destination recommendations using SQL Server stored procedures
- Interest-based destination matching
- Hotel and transport selection
- Attraction and itinerary planning
- Trip budget estimation
- Booking creation and management
- User booking history
- Booking cancellation
- Administrator dashboard
- Secure HTTPS proxy support for Render deployments
- Responsive Bootstrap interface

## Technology Stack

- .NET 10
- ASP.NET Core MVC
- Entity Framework Core
- ASP.NET Core Identity
- Microsoft SQL Server
- SQL views and stored procedures
- Bootstrap and Bootstrap Icons
- Docker
- Render
- Somee SQL Server hosting

## Project Structure

```text
Controllers/       MVC controllers and request handlers
Data/              Entity Framework database context
Helpers/           Shared application helper classes
Logging/           Application logging providers
Models/            Database entities and domain models
Services/          Business and data-access services
ViewModels/        MVC view models
Views/             Razor views
wwwroot/           CSS, JavaScript, and static images
Program.cs         Application startup and dependency registration
STM.csproj         Project dependencies and build configuration
Dockerfile         Container build configuration
```

## Prerequisites

- .NET 10 SDK
- SQL Server or SQL Server-compatible hosting
- Visual Studio 2022 or Visual Studio Code
- Git
- Docker, optionally, for containerized execution

## Local Setup

### 1. Clone the repository

```bash
git clone https://github.com/Oscarv2005/Smart_Travel_Planner.git
cd Smart_Travel_Planner
```

### 2. Configure the database connection

Add the SQL Server connection string using User Secrets:

```bash
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=YOUR_SERVER;Database=YOUR_DATABASE;User Id=YOUR_USER;Password=YOUR_PASSWORD;TrustServerCertificate=True"
```

Alternatively, set it in `appsettings.Development.json`. Never commit database credentials or passwords to GitHub.

### 3. Restore dependencies

```bash
dotnet restore STM.csproj
```

### 4. Run the application

```bash
dotnet run --project STM.csproj
```

Open the URL shown in the terminal, usually:

```text
https://localhost:PORT
```

## Database Setup

Create or update the application tables, Identity tables, views, and stored procedures before running the application.

The database must include:

- `AspNetUsers` and the other ASP.NET Identity tables
- `Users`
- `Destinations`
- `Interests`
- `DestinationInterests`
- `Hotels`
- `TransportOptions`
- `Attractions`
- `Trips`
- `ItineraryItems`
- `Bookings`
- `Expenses`

Required database objects:

```text
vw_UserBookings
vw_TripBudgetSummary
sp_RecommendDestinations
sp_EstimateTripCost
sp_CancelBooking
```

## Admin Account

Configure demo credentials as environment variables or User Secrets. Do not store real passwords in source files.

Example environment variable names:

```text
AdminEmail
AdminPassword
DemoPassword
```

The application includes an Identity seeder that creates or updates the configured demo users and administrator account when the app starts.

## Docker Deployment

Build the image:

```bash
docker build -t smart-travel-planner .
```

Run the container:

```bash
docker run -p 8080:8080 \
  -e ConnectionStrings__DefaultConnection="YOUR_CONNECTION_STRING" \
  smart-travel-planner
```

Open:

```text
http://localhost:8080
```

## Render Deployment

Configure these environment variables in Render:

```text
ConnectionStrings__DefaultConnection=YOUR_SQL_SERVER_CONNECTION_STRING
AdminEmail=YOUR_ADMIN_EMAIL
AdminPassword=YOUR_ADMIN_PASSWORD
DemoPassword=YOUR_DEMO_PASSWORD
ASPNETCORE_ENVIRONMENT=Production
```

The deployed container is configured to listen on port `10000` through Render's platform routing.

## Database Notes

- Use the same SQL Server database in local development and Render.
- Database scripts that contain `DROP TABLE` statements can permanently delete application data.
- Back up data before recreating tables.
- Views and stored procedures must be created in the connected database.
- The application code queries `dbo.vw_UserBookings` and `dbo.sp_RecommendDestinations`.

## Development Warnings

- Missing static images produce HTTP `404` responses.
- An antiforgery key warning can occur when ASP.NET Core Data Protection keys are not stored persistently.
- For production, use persistent Data Protection storage or a key vault and configure HTTPS forwarding correctly.
- Never expose database passwords, API keys, or admin credentials in README examples or commit history.

## License

No license has been added to this repository yet. Add a license file before distributing the project publicly.
