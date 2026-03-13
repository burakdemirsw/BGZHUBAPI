# Projects and dependencies analysis

This document provides a comprehensive overview of the projects and their dependencies in the context of upgrading to .NETCoreApp,Version=v10.0.

## Table of Contents

- [Executive Summary](#executive-Summary)
  - [Highlevel Metrics](#highlevel-metrics)
  - [Projects Compatibility](#projects-compatibility)
  - [Package Compatibility](#package-compatibility)
  - [API Compatibility](#api-compatibility)
- [Aggregate NuGet packages details](#aggregate-nuget-packages-details)
- [Top API Migration Challenges](#top-api-migration-challenges)
  - [Technologies and Features](#technologies-and-features)
  - [Most Frequent API Issues](#most-frequent-api-issues)
- [Projects Relationship Graph](#projects-relationship-graph)
- [Project Details](#project-details)

  - [Core\Application\Application.csproj](#coreapplicationapplicationcsproj)
  - [Core\Domain\Domain.csproj](#coredomaindomaincsproj)
  - [Infrastructure\Persistance\Persistance.csproj](#infrastructurepersistancepersistancecsproj)
  - [Presentation\Api\Api.csproj](#presentationapiapicsproj)


## Executive Summary

### Highlevel Metrics

| Metric | Count | Status |
| :--- | :---: | :--- |
| Total Projects | 4 | 3 require upgrade |
| Total NuGet Packages | 5 | 1 need upgrade |
| Total Code Files | 97 |  |
| Total Code Files with Incidents | 3 |  |
| Total Lines of Code | 2438 |  |
| Total Number of Issues | 7 |  |
| Estimated LOC to modify | 0+ | at least 0,0% of codebase |

### Projects Compatibility

| Project | Target Framework | Difficulty | Package Issues | API Issues | Est. LOC Impact | Description |
| :--- | :---: | :---: | :---: | :---: | :---: | :--- |
| [Core\Application\Application.csproj](#coreapplicationapplicationcsproj) | net472 | 🟢 Low | 0 | 0 |  | ClassicClassLibrary, Sdk Style = False |
| [Core\Domain\Domain.csproj](#coredomaindomaincsproj) | net472 | 🟢 Low | 0 | 0 |  | ClassicClassLibrary, Sdk Style = False |
| [Infrastructure\Persistance\Persistance.csproj](#infrastructurepersistancepersistancecsproj) | net472 | 🟢 Low | 1 | 0 |  | ClassicClassLibrary, Sdk Style = False |
| [Presentation\Api\Api.csproj](#presentationapiapicsproj) | net10.0 | ✅ None | 0 | 0 |  | AspNetCore, Sdk Style = True |

### Package Compatibility

| Status | Count | Percentage |
| :--- | :---: | :---: |
| ✅ Compatible | 4 | 80,0% |
| ⚠️ Incompatible | 0 | 0,0% |
| 🔄 Upgrade Recommended | 1 | 20,0% |
| ***Total NuGet Packages*** | ***5*** | ***100%*** |

### API Compatibility

| Category | Count | Impact |
| :--- | :---: | :--- |
| 🔴 Binary Incompatible | 0 | High - Require code changes |
| 🟡 Source Incompatible | 0 | Medium - Needs re-compilation and potential conflicting API error fixing |
| 🔵 Behavioral change | 0 | Low - Behavioral changes that may require testing at runtime |
| ✅ Compatible | 1727 |  |
| ***Total APIs Analyzed*** | ***1727*** |  |

## Aggregate NuGet packages details

| Package | Current Version | Suggested Version | Projects | Description |
| :--- | :---: | :---: | :--- | :--- |
| EntityFramework | 6.5.1 |  | [Persistance.csproj](#infrastructurepersistancepersistancecsproj) | ✅Compatible |
| Microsoft.AspNetCore.Authentication.JwtBearer | 10.0.5 |  | [Api.csproj](#presentationapiapicsproj) | ✅Compatible |
| Microsoft.AspNetCore.OpenApi | 10.0.4 |  | [Api.csproj](#presentationapiapicsproj) | ✅Compatible |
| Microsoft.Extensions.DependencyInjection.Abstractions | 8.0.2 | 10.0.5 | [Persistance.csproj](#infrastructurepersistancepersistancecsproj) | NuGet paketinin yükseltilmesi önerilir |
| Scalar.AspNetCore | 2.13.8 |  | [Api.csproj](#presentationapiapicsproj) | ✅Compatible |

## Top API Migration Challenges

### Technologies and Features

| Technology | Issues | Percentage | Migration Path |
| :--- | :---: | :---: | :--- |

### Most Frequent API Issues

| API | Count | Percentage | Category |
| :--- | :---: | :---: | :--- |

## Projects Relationship Graph

Legend:
📦 SDK-style project
⚙️ Classic project

```mermaid
flowchart LR
    P1["<b>⚙️&nbsp;Domain.csproj</b><br/><small>net472</small>"]
    P2["<b>📦&nbsp;Api.csproj</b><br/><small>net10.0</small>"]
    P3["<b>⚙️&nbsp;Application.csproj</b><br/><small>net472</small>"]
    P4["<b>⚙️&nbsp;Persistance.csproj</b><br/><small>net472</small>"]
    P2 --> P3
    P2 --> P1
    P2 --> P4
    P3 --> P1
    P4 --> P1
    P4 --> P3
    click P1 "#coredomaindomaincsproj"
    click P2 "#presentationapiapicsproj"
    click P3 "#coreapplicationapplicationcsproj"
    click P4 "#infrastructurepersistancepersistancecsproj"

```

## Project Details

<a id="coreapplicationapplicationcsproj"></a>
### Core\Application\Application.csproj

#### Project Info

- **Current Target Framework:** net472
- **Proposed Target Framework:** net10.0
- **SDK-style**: False
- **Project Kind:** ClassicClassLibrary
- **Dependencies**: 1
- **Dependants**: 2
- **Number of Files**: 28
- **Number of Files with Incidents**: 1
- **Lines of Code**: 291
- **Estimated LOC to modify**: 0+ (at least 0,0% of the project)

#### Dependency Graph

Legend:
📦 SDK-style project
⚙️ Classic project

```mermaid
flowchart TB
    subgraph upstream["Dependants (2)"]
        P2["<b>📦&nbsp;Api.csproj</b><br/><small>net10.0</small>"]
        P4["<b>⚙️&nbsp;Persistance.csproj</b><br/><small>net472</small>"]
        click P2 "#presentationapiapicsproj"
        click P4 "#infrastructurepersistancepersistancecsproj"
    end
    subgraph current["Application.csproj"]
        MAIN["<b>⚙️&nbsp;Application.csproj</b><br/><small>net472</small>"]
        click MAIN "#coreapplicationapplicationcsproj"
    end
    subgraph downstream["Dependencies (1"]
        P1["<b>⚙️&nbsp;Domain.csproj</b><br/><small>net472</small>"]
        click P1 "#coredomaindomaincsproj"
    end
    P2 --> MAIN
    P4 --> MAIN
    MAIN --> P1

```

### API Compatibility

| Category | Count | Impact |
| :--- | :---: | :--- |
| 🔴 Binary Incompatible | 0 | High - Require code changes |
| 🟡 Source Incompatible | 0 | Medium - Needs re-compilation and potential conflicting API error fixing |
| 🔵 Behavioral change | 0 | Low - Behavioral changes that may require testing at runtime |
| ✅ Compatible | 57 |  |
| ***Total APIs Analyzed*** | ***57*** |  |

<a id="coredomaindomaincsproj"></a>
### Core\Domain\Domain.csproj

#### Project Info

- **Current Target Framework:** net472
- **Proposed Target Framework:** net10.0
- **SDK-style**: False
- **Project Kind:** ClassicClassLibrary
- **Dependencies**: 0
- **Dependants**: 3
- **Number of Files**: 26
- **Number of Files with Incidents**: 1
- **Lines of Code**: 499
- **Estimated LOC to modify**: 0+ (at least 0,0% of the project)

#### Dependency Graph

Legend:
📦 SDK-style project
⚙️ Classic project

```mermaid
flowchart TB
    subgraph upstream["Dependants (3)"]
        P2["<b>📦&nbsp;Api.csproj</b><br/><small>net10.0</small>"]
        P3["<b>⚙️&nbsp;Application.csproj</b><br/><small>net472</small>"]
        P4["<b>⚙️&nbsp;Persistance.csproj</b><br/><small>net472</small>"]
        click P2 "#presentationapiapicsproj"
        click P3 "#coreapplicationapplicationcsproj"
        click P4 "#infrastructurepersistancepersistancecsproj"
    end
    subgraph current["Domain.csproj"]
        MAIN["<b>⚙️&nbsp;Domain.csproj</b><br/><small>net472</small>"]
        click MAIN "#coredomaindomaincsproj"
    end
    P2 --> MAIN
    P3 --> MAIN
    P4 --> MAIN

```

### API Compatibility

| Category | Count | Impact |
| :--- | :---: | :--- |
| 🔴 Binary Incompatible | 0 | High - Require code changes |
| 🟡 Source Incompatible | 0 | Medium - Needs re-compilation and potential conflicting API error fixing |
| 🔵 Behavioral change | 0 | Low - Behavioral changes that may require testing at runtime |
| ✅ Compatible | 729 |  |
| ***Total APIs Analyzed*** | ***729*** |  |

<a id="infrastructurepersistancepersistancecsproj"></a>
### Infrastructure\Persistance\Persistance.csproj

#### Project Info

- **Current Target Framework:** net472
- **Proposed Target Framework:** net10.0
- **SDK-style**: False
- **Project Kind:** ClassicClassLibrary
- **Dependencies**: 2
- **Dependants**: 1
- **Number of Files**: 28
- **Number of Files with Incidents**: 1
- **Lines of Code**: 870
- **Estimated LOC to modify**: 0+ (at least 0,0% of the project)

#### Dependency Graph

Legend:
📦 SDK-style project
⚙️ Classic project

```mermaid
flowchart TB
    subgraph upstream["Dependants (1)"]
        P2["<b>📦&nbsp;Api.csproj</b><br/><small>net10.0</small>"]
        click P2 "#presentationapiapicsproj"
    end
    subgraph current["Persistance.csproj"]
        MAIN["<b>⚙️&nbsp;Persistance.csproj</b><br/><small>net472</small>"]
        click MAIN "#infrastructurepersistancepersistancecsproj"
    end
    subgraph downstream["Dependencies (2"]
        P1["<b>⚙️&nbsp;Domain.csproj</b><br/><small>net472</small>"]
        P3["<b>⚙️&nbsp;Application.csproj</b><br/><small>net472</small>"]
        click P1 "#coredomaindomaincsproj"
        click P3 "#coreapplicationapplicationcsproj"
    end
    P2 --> MAIN
    MAIN --> P1
    MAIN --> P3

```

### API Compatibility

| Category | Count | Impact |
| :--- | :---: | :--- |
| 🔴 Binary Incompatible | 0 | High - Require code changes |
| 🟡 Source Incompatible | 0 | Medium - Needs re-compilation and potential conflicting API error fixing |
| 🔵 Behavioral change | 0 | Low - Behavioral changes that may require testing at runtime |
| ✅ Compatible | 941 |  |
| ***Total APIs Analyzed*** | ***941*** |  |

<a id="presentationapiapicsproj"></a>
### Presentation\Api\Api.csproj

#### Project Info

- **Current Target Framework:** net10.0✅
- **SDK-style**: True
- **Project Kind:** AspNetCore
- **Dependencies**: 3
- **Dependants**: 0
- **Number of Files**: 17
- **Lines of Code**: 778
- **Estimated LOC to modify**: 0+ (at least 0,0% of the project)

#### Dependency Graph

Legend:
📦 SDK-style project
⚙️ Classic project

```mermaid
flowchart TB
    subgraph current["Api.csproj"]
        MAIN["<b>📦&nbsp;Api.csproj</b><br/><small>net10.0</small>"]
        click MAIN "#presentationapiapicsproj"
    end
    subgraph downstream["Dependencies (3"]
        P3["<b>⚙️&nbsp;Application.csproj</b><br/><small>net472</small>"]
        P1["<b>⚙️&nbsp;Domain.csproj</b><br/><small>net472</small>"]
        P4["<b>⚙️&nbsp;Persistance.csproj</b><br/><small>net472</small>"]
        click P3 "#coreapplicationapplicationcsproj"
        click P1 "#coredomaindomaincsproj"
        click P4 "#infrastructurepersistancepersistancecsproj"
    end
    MAIN --> P3
    MAIN --> P1
    MAIN --> P4

```

### API Compatibility

| Category | Count | Impact |
| :--- | :---: | :--- |
| 🔴 Binary Incompatible | 0 | High - Require code changes |
| 🟡 Source Incompatible | 0 | Medium - Needs re-compilation and potential conflicting API error fixing |
| 🔵 Behavioral change | 0 | Low - Behavioral changes that may require testing at runtime |
| ✅ Compatible | 0 |  |
| ***Total APIs Analyzed*** | ***0*** |  |

