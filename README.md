## Exchange Rates API, aka DevOps training ground

Small .NET web API which I selected as a convenient test subject for personal CI/CD / DevOps learning, though initially it was just a coding task from studies. Already did on it: deployment and hosting, Docker Compose, web proxy, Slack integration, linting in pipeline, custom logging. And bumped into, and fixed a couple bugs that could production-like-ly cost me money :)

[![Build -> Lint -> Test -> Slack Notify](https://github.com/astk4/currency-exchange-api/actions/workflows/dotnet-pipeline.yml/badge.svg)](https://github.com/astk4/currency-exchange-api/actions/workflows/dotnet-pipeline.yml) ![Status](https://img.shields.io/badge/status-completed-green)

### How to launch
1. Clone the repository
```
https://github.com/astk4/currency-exchange-api.git
```

2. Sign up/in to external APIs and obtain keys
    - **(1)** currency data here: https://openexchangerates.org
    - **(2)** exchange rates here: https://v6.exchangerate-api.com

3. Go into the main project folder - `CurrencyExchangeAPI`

Here the setup diverges:

<details>
    <summary> 
        <b>With Docker</b>
    </summary>

<hr/>

4. Paste external API keys in the variables in `.env.example` file:
    - (1) currency data key: `CURRENCY_DATA_API_KEY`
    - (2) exchange rates key: `EXCHANGE_RATE_API_KEY`

5. Rename  `.env.example` file to just `.env`. *Optionally, you can also specify your values for other variables in this file, which are DB credentials and ports.*

6. Ensure Docker is running by now.
7. Launch the project
    ```
    docker compose up
    ```

8. The API URL is http://localhost:5021/ (or the port value you specified yourself in `.env`). But there is no SwaggerGen, so call the endpoints directly with browser or with other clients.

</details>

<br/>

<details>
    <summary> 
        <b>Locally, without Docker - PostgreSQL required</b>
    </summary>

<hr/>
    
4. Paste external API keys in slots in the `appsettings.json` file:
    - (1) currency data key: `API -> OpenExchangeRates -> Key`
    - (2) exchange rates key: `API -> ExchangeRateAPI -> Key`

5. Insert your connection string for PostgreSQL into slot `Data -> Postgres -> Main -> ConnectionString` in this same file. For example this (port 5432 is default for postgresql):
    ```
    User ID=<your_username>;Password=<your_pwd>;Host=localhost;Port=5432;Database=CurrencyExchangeProject;SearchPath=money_api;
    ```

    **Creating the database yourself is not mandatory, there is a migration in code to create DB if it doesn't exist*

6. Run the project:
    ```
    dotnet run
    ```

7. Go to project swagger at http://localhost:5021/swagger
    - Or if that does not work, look for the line "Now listening on..." in the just launched console and follow that URL + "/swagger"

</details>


### Tech stack

- API itself [![.NET 6 | ASP.NET Core](https://img.shields.io/badge/.NET%206.0-ASP.NET%20Core-blueviolet?logo=dotnet&style=for-the-badge)](https://learn.microsoft.com/en-us/aspnet/core/?view=aspnetcore-6.0) 
- Data access [![PostgreSQL](https://img.shields.io/badge/PostgreSQL-316192?logo=postgresql&logoColor=white&style=for-the-badge)](https://www.postgresql.org/) [![Dapper](https://img.shields.io/badge/Dapper-aa0000?style=for-the-badge)](https://dappertutorial.net)
- Tests [![xUnit](https://ez-badges.vercel.app/badge?text=xUnit&bgColor=cfe2ff&textColor=black&icon=https%3A%2F%2Fxunit.net%2Flogo.svg&iconColor=000000&style=for-the-badge/)](https://xunit.net) [![Moq](https://img.shields.io/badge/Moq-black?labelColor=yellow&style=for-the-badge)](https://github.com/devlooped/moq)
- CI/CD [![GitHub Actions](https://img.shields.io/badge/GitHub%20Actions-333333?style=for-the-badge&logo=github-actions)](https://github.com/astk4/mar-in-time/actions) [![Docker Compose](https://img.shields.io/badge/Docker-Compose-061D2F?logo=docker&logoColor=white&labelColor=230db7&style=for-the-badge)](https://docs.docker.com/compose/)
- Deployment [![Fly.io](https://img.shields.io/badge/Fly.io-24175B?style=for-the-badge&logo=fly.io)](https://fly.io)
[![Cloudflare](https://img.shields.io/badge/Cloudflare-%23F38020.svg?style=for-the-badge&logo=Cloudflare&logoColor=white)](https://www.cloudflare.com/products/workers/)
[![Aiven](https://ez-badges.vercel.app/badge?text=Aiven&bgColor=05090f&textColor=white&edges=square&icon=https%3A%2F%2Faiven.io%2Fremix-assets%2Flogo-aiven-white-DtXKUo9P.svg&iconColor=white)](https://aiven.io)

### Endpoints (screenshots)
<details>
    <summary> expand for screenshots </summary>

<img height="684" alt="swagger rates" src="https://github.com/user-attachments/assets/de4ee58a-e86f-4d1d-917d-8b676bc84d96" />
<img height="485" alt="swagger list" src="https://github.com/user-attachments/assets/4d6f46ec-d2c5-4721-9e98-83c817452a7d" />
<img height="523" alt="swagger add" src="https://github.com/user-attachments/assets/605792f4-7b25-425e-9e23-21b9f7bc80b3" />

</details>

### Features

#### API itself:
- Data access with Dapper (text SQL queries, but auto mapping of results)
- Custom JSON converters to deserialize response *objects* into currency/exchange *collections*
- Background service that refreshes exchange rates every hour and stores them both in database and MemoryCache
- Injecting DB connection string with Options pattern

#### Tests:
- Unit: 
    - JSON deserialization
    - DB service
    - Calculation of exchange rates "matrix" from a collection of 1 currency rates
- Integration:
    - Parsing responses from external APIs
    - Business logic for controller actions
    - Data refresh background service

#### DevOps matters:
 - Dockerfile for main project + docker-compose with postgres
 - Deployment to Fly.io
 - Non-default DB schema (for DB hosting, which is aiven.io)
 - Web proxy for any IP access (unlike ipv6 only available on Fly.io)
 - Slack message sent after CI/CD pipeline with result info (in any case)
 - MS Extensions logging to a text file 
