# Logistica.Agentes

Plataforma de orquestación agéntica y recuperación aumentada por contexto (RAG) construida sobre **.NET 10**, **Semantic Kernel**, proveedores de IA como **Gemini**, **Azure OpenAI** y **Ollama**, **Model Context Protocol (MCP)** y **PostgreSQL + pgvector**, orientada a flujos operativos de logística.

> **Estado del repositorio:** Este documento distingue entre las capacidades implementadas y las mejoras planificadas, como gobernanza ampliada y conexión en runtime de políticas RBAC por agente.

## Tabla de contenidos

* [Overview](#overview)
* [Architecture](#architecture)
* [Agentic Workflow](#agentic-workflow)
* [RAG](#rag)
* [Security](#security)
* [Execution Guide](#execution-guide)
* [Roadmap](#roadmap)
* [Demo](#demo)

## Overview

### Problema que resuelve

Los procesos operativos y de consulta en logística suelen depender de información documental dispersa, reglas de negocio específicas y acciones o consultas sobre sistemas externos que requieren validación y control de ejecución. Resolver estos escenarios únicamente con prompts libres o llamadas directas a un LLM introduce riesgos de falta de contexto, invocaciones descontroladas de herramientas y ausencia de límites operativos.

### Objetivos

* **Orquestación controlada de agentes:** ejecutar razonamiento asistido por LLM sobre **.NET 10** y **Semantic Kernel**, acotando el ciclo de uso de herramientas (límite de hasta 8 ciclos) y validando cada invocación.
* **Recuperación semántica de contexto:** indexar documentación de negocio y recuperarla vectorialmente sobre **PostgreSQL + pgvector** para fundamentar las respuestas del agente.
* **Integración estandarizada de herramientas:** descubrir, filtrar por *allowlist* y ejecutar herramientas a través de un servidor **MCP**.
* **Base de seguridad y trazabilidad técnica:** proteger el acceso a la API mediante **JWT (RS256)**, gestión externa de claves/credenciales y cobertura de pruebas unitarias y de integración.

## Architecture

La solución está organizada en **.NET 10** separando responsabilidades entre presentación/API, núcleo de negocio y datos, ecosistema agéntico, servicios externos y pruebas.

### Proyectos de la solución

* **9 proyectos funcionales:**
  * Presentación / API: `Logistica.Agentes.Api` y `Logistica.Agentes.Blazor`.
  * Núcleo: `Logistica.Agentes.Dominio`, `Logistica.Agentes.Aplicacion` y `Logistica.Agentes.Infraestructura`.
  * IA y recuperación: `Logistica.Agentes.CoreIA`, `Logistica.Agentes.IA` y `Logistica.Agentes.Rag`.
  * Integración MCP: `Logistica.Agentes.Mcp`.
* **2 proyectos de pruebas:** `Logistica.Agentes.UnitTests` y `Logistica.Agentes.IntegrationTests`.

### Diagrama de arquitectura (.NET 10)

```mermaid
flowchart TB
    User([Usuario])

    subgraph Presentation["Capa de Presentación"]
        UI["Blazor - Demo UI"]
        API["API - Minimal API / JWT"]
    end

    subgraph Core["Núcleo de Negocio (.NET 10)"]
        App["Aplicación"]
        Dom["Dominio"]
        Infra["Infraestructura"]
        Rag["Logistica.Agentes.Rag"]
    end

    subgraph Agentic["Ecosistema Agéntico"]
        Runtime["IA - AgentRuntime"]
        Agents["IA - Agentes"]
        Mcp["Mcp - MCP Server"]
    end

    subgraph External["Servicios Externos"]
        PG[("PostgreSQL + pgvector")]
        LLM["Gemini / Azure OpenAI / Ollama"]
    end

    subgraph Tests["Testing"]
        T["UnitTests / IntegrationTests"]
    end

    User --> UI
    UI --> API
    API --> App
    API --> Runtime
    App --> Dom
    Infra --> Dom
    Infra --> PG
    Rag --> PG
    Rag --> LLM
    Runtime --> Agents
    Runtime --> Rag
    Runtime --> LLM
    Runtime --> Mcp
    T -.-> Core
    T -.-> Agentic
```

## Agentic Workflow

El flujo de ejecución combina recuperación semántica previa, orquestación con **Semantic Kernel** y el proveedor de IA configurado, además de un bucle controlado de herramientas expuestas vía **MCP**.

### Mecanismos clave implementados

* **Contexto RAG + Agente de dominio:** la consulta atraviesa la capa de autenticación/autorización de la API, recupera contexto relevante desde `pgvector` y se entrega al agente de dominio orquestado por `AgentRuntime`.
* **Descubrimiento y filtrado por *allowlist*:** las herramientas disponibles en el servidor MCP se descubren y filtran según la *allowlist* asignada al agente antes de su uso.
* **Validación y límite de ciclos:** cada solicitud de herramienta pasa por validación previa a su ejecución en MCP y el bucle está acotado a un **máximo de 8 ciclos** de herramientas para evitar iteraciones abiertas.

### Diagrama de flujo del agente

```mermaid
flowchart TD
    A([Usuario envía consulta]) --> B["API: Autenticación y Autorización JWT"]
    B --> C["Endpoint del Agente"]
    C --> D["Búsqueda semántica RAG"]
    D --> E[("Recuperación de contexto desde pgvector")]
    E --> F["Agente de Dominio + AgentRuntime"]
    F --> G["Descubrimiento de herramientas MCP"]
    G --> H["Filtrado por allowlist del agente"]
    H -->     I["Semantic Kernel + proveedor configurado"]
    I --> J{"¿Solicita una herramienta?\n(Máx. 8 ciclos)"}
    J -- Sí --> K["Validación de herramienta"]
    K --> L["Ejecución en MCP Server"]
    L --> M["Resultado de herramienta"]
    M --> I
    J -- No --> N["Respuesta final"]
    N --> O["API devuelve respuesta"]
    O --> P([Usuario])
```

## RAG

El subsistema RAG separa la **ingesta y vectorización** de documentos de negocio de la **recuperación semántica** en tiempo de consulta, persistiendo los vectores en **PostgreSQL** con la extensión **pgvector**.

### Pipeline de ingesta y consulta

1. **Ingesta:** los documentos de negocio se dividen en fragmentos (*chunking*), se transforman en embeddings mediante **Gemini** y se almacenan en **PostgreSQL + pgvector**.
2. **Consulta:** la pregunta del usuario se convierte en embedding, se ejecuta una búsqueda por similitud vectorial en `pgvector` y los fragmentos más relevantes se inyectan como contexto para el agente y el modelo **Gemini**.

### Diagrama de arquitectura RAG

```mermaid
flowchart LR
    subgraph Ingesta["Pipeline de Ingesta"]
        direction TB
        D1["Documentos de negocio"] --> D2["Fragmentación (Chunking)"]
        D2 --> D3["Generación de embeddings\n(Gemini)"]
        D3 --> DB[("PostgreSQL + pgvector")]
    end

    subgraph Consulta["Pipeline de Consulta"]
        direction TB
        Q1["Consulta del usuario"] --> Q2["Embedding de la consulta"]
        Q2 --> DB
        DB --> Q3["Búsqueda por similitud"]
        Q3 --> Q4["Fragmentos relevantes"]
        Q4 --> Q5["Contexto para el agente\n(LLM - Gemini)"]
        Q5 --> Q6["Respuesta contextualizada"]
    end
```

## Security

### Estado actual (Implementado)

* **Autenticación JWT con firma asimétrica (RS256):** las claves RSA se configuran mediante rutas externas al código fuente. Los tokens se obtienen en `POST /api/auth/token`.
* **Usuarios y roles en PostgreSQL:** las contraseñas se guardan como hashes generados por ASP.NET Core Identity. La API valida firma, `issuer`, `audience` y expiración del token.
* **Autorización por funcionalidad:** `Administrador` accede a todas las funcionalidades; `OperadorLogistica` tiene acceso a pedidos y entregas.

### Usuarios de demostración y roles

El entorno contempla dos perfiles base para pruebas y demostración:

| Usuario | Rol / Perfil | Gestión de contraseña |
| :--- | :--- | :--- |
| `usuario_administrador` | Administrador; acceso a pedidos, agentes, manufactura y RAG | Se define durante la inicialización y se persiste como hash en PostgreSQL. |
| `usuario_logistica` | Operador de logística; acceso a pedidos y entregas | Se define durante la inicialización y se persiste como hash en PostgreSQL. |

El bootstrap de estas cuentas está deshabilitado por defecto. Para una base de datos nueva, habilítelo con `AUTH_BOOTSTRAP_ENABLED=true` y configure ambas contraseñas (mínimo 12 caracteres) en el entorno. El inicializador las hashea antes de persistirlas. Una vez creadas las cuentas, vuelva a deshabilitar el bootstrap. No guarde contraseñas ni claves privadas en el repositorio.

### Distinción importante: RBAC por agente

* La API sí aplica autorización por rol y funcionalidad. La política RBAC de herramientas por agente cuenta con contrato y pruebas unitarias, pero su integración en el flujo de ejecución del agente sigue pendiente.

### Flujo de autenticación y autorización

```mermaid
sequenceDiagram
    actor U as Usuario / Swagger
    participant API as API .NET (Minimal API)
    participant JWT as JWT Service (RS256)
    participant EP as Endpoints Protegidos

    U->>API: POST /api/auth/token (credenciales de bootstrap)
    API->>JWT: Validar credenciales y emitir token
    Note over JWT: Firma con clave privada RSA<br/>(fuera del código fuente)
    JWT-->>API: JWT (claims, roles, issuer, audience, exp)
    API-->>U: 200 OK { accessToken }

    U->>EP: Request + Authorization: Bearer <JWT>
    EP->>API: Validar token con clave pública RSA
    API->>API: Verificar firma, issuer, audience, exp y políticas
    alt Token y políticas válidos
        API-->>U: 200 OK (respuesta del recurso/agente)
    else Inválido o sin permisos
        API-->>U: 401 Unauthorized / 403 Forbidden
    end
```

## Execution Guide

### Prerrequisitos

* **.NET 10 SDK** y **Docker Compose**.
* **OpenSSL** para generar el par de claves RSA.

### 1. Preparar claves y configuración

Generar un par de claves RSA para JWT fuera del repositorio. La carpeta `secrets/` está excluida de Git:

```powershell
New-Item -ItemType Directory -Force secrets\jwt
openssl genrsa -out secrets\jwt\private.pem 2048
openssl rsa -in secrets\jwt\private.pem -pubout -out secrets\jwt\public.pem
```

Copiar `.env.example` a `.env` y configurar `POSTGRES_ADMIN_PASSWORD` y `LOGISTICA_DB_PASSWORD`. Para Gemini, configure también `GEMINI_API_KEY`. Si la base de datos es nueva, habilite el bootstrap y defina `AUTH_BOOTSTRAP_ADMINISTRATOR_PASSWORD` y `AUTH_BOOTSTRAP_LOGISTICS_PASSWORD`.

### 2. Iniciar PostgreSQL y aplicar migraciones

```powershell
docker compose up -d postgres
$env:ConnectionStrings__LogisticaDb = "Host=localhost;Port=5432;Database=logistica;Username=logistica_app;Password=<LOGISTICA_DB_PASSWORD>;SSL Mode=Disable"
dotnet ef database update --project src/Logistica.Agentes.Infraestructura/Logistica.Agentes.Infraestructura.csproj --startup-project src/Logistica.Agentes.Api/Logistica.Agentes.Api.csproj
Remove-Item Env:\ConnectionStrings__LogisticaDb
```

Reemplace `<LOGISTICA_DB_PASSWORD>` por el valor configurado en `.env`. Si no tiene instalada la herramienta EF, instale `dotnet-ef` versión 10.

### 3. Iniciar la aplicación

```powershell
docker compose up --build -d
```

La API queda disponible en `http://localhost:5041`; Swagger está en `http://localhost:5041/swagger` cuando corre en Development. Para iniciar también la interfaz Blazor, ejecute `dotnet run --project src/Logistica.Agentes.Blazor/Logistica.Agentes.Blazor.csproj`; su dirección local es `http://localhost:5225`.

En Swagger, obtenga un token con `POST /api/auth/token` usando una de las cuentas inicializadas y autorice las solicitudes protegidas con `Bearer <token>`.

## Roadmap

Las siguientes líneas están identificadas como **evoluciones / mejoras no implementadas o pendientes de conexión** respecto del estado actual:

* **Integración de RBAC por agente en runtime:** conectar el contrato y los tests existentes de autorización por agente al pipeline de ejecución real.
* **Gobernanza y observabilidad:** ampliar auditoría, trazabilidad y controles operativos para despliegues productivos.

## Demo

La solución incluye una interfaz Blazor para conversar con los agentes y Swagger para explorar la API. Consulte la guía de ejecución para iniciarlos localmente.