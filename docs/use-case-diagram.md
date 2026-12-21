# Use-case diagram (SwissGrid 2.2)

Two editable sources of the same diagram are given below.

- **PlantUML** draws real UML use-case notation (stick-figure actor and ovals). You can
  paste it into <https://www.plantuml.com/plantuml> or use the PlantUML extension for
  VS Code to export a PNG or SVG for the report.
- **Mermaid** renders directly on GitHub and in VS Code's Markdown preview. It does not
  support UML use-case shapes, so it uses a flowchart that looks similar.

## PlantUML (recommended for the report)

```plantuml
@startuml
left to right direction
skinparam packageStyle rectangle
actor "Organizer" as OR
actor "Arbiter" as AR
actor "File System" as FS <<secondary>>
actor "Printer" as PR <<secondary>>

rectangle "SwissGrid" {
  usecase "UC-01 Create tournament" as UC1
  usecase "UC-02 Open a stored tournament" as UC2
  usecase "UC-03 Edit tournament details\n(rules, officials, time control)" as UC3
  usecase "UC-04 Manage players\n(add / edit / remove, FIDE ID, title)" as UC4
  usecase "UC-05 Start tournament" as UC5
  usecase "UC-06 Generate next round\n(Swiss pairing)" as UC6
  usecase "UC-07 View pairings" as UC7
  usecase "UC-08 Enter results\n(incl. forfeits)" as UC8
  usecase "UC-09 Correct a result\n(any earlier round)" as UC9
  usecase "UC-10 Withdraw / reinstate player" as UC10
  usecase "UC-11 Add a late entry" as UC11
  usecase "UC-12 View standings\n(5 tie-breaks, rating change)" as UC12
  usecase "UC-13 View dashboard statistics" as UC13
  usecase "UC-14 Complete tournament" as UC14
  usecase "UC-15 View final results" as UC15
  usecase "UC-16 Decide a tie for first place" as UC16
  usecase "UC-17 Print pairings / standings" as UC17
  usecase "UC-18 Save tournament" as UC18
  usecase "UC-19 Export / import JSON" as UC19
  usecase "UC-20 Duplicate tournament" as UC20
  usecase "UC-21 Delete tournament" as UC21
  usecase "UC-22 Export reports\n(PDF, Excel, TRF)" as UC22
  usecase "Validate input" as VAL
}

OR --> UC1
OR --> UC2
OR --> UC3
OR --> UC4
OR --> UC19
OR --> UC20
OR --> UC21
OR --> UC22
AR --> UC2
AR --> UC5
AR --> UC6
AR --> UC7
AR --> UC8
AR --> UC10
AR --> UC12
AR --> UC13
AR --> UC14
AR --> UC15

UC3 ..> VAL : <<include>>
UC4 ..> VAL : <<include>>
UC5 ..> VAL : <<include>>
UC8 ..> VAL : <<include>>
UC1 ..> UC18 : <<include>>
UC4 ..> UC18 : <<include>>
UC6 ..> UC18 : <<include>>
UC8 ..> UC18 : <<include>>
UC10 ..> UC18 : <<include>>
UC20 ..> UC18 : <<include>>
UC6 .> UC5 : <<extend>>\n(offer round 1)
UC9 .> UC8 : <<extend>>\n(earlier round)
UC11 .> UC4 : <<extend>>\n(after the start)
UC16 .> UC15 : <<extend>>\n(first place shared)
UC17 .> UC7 : <<extend>>
UC17 .> UC12 : <<extend>>

UC2 --> FS
UC18 --> FS
UC19 --> FS
UC21 --> FS
UC22 --> FS
UC17 --> PR
@enduml
```

## Mermaid (flowchart approximation)

```mermaid
flowchart LR
    OR(["👤 Organizer"])
    AR(["👤 Arbiter"])
    FS(["🗄️ File System"])
    PR(["🖨️ Printer"])

    subgraph SYS["SwissGrid"]
        UC1(["UC-01 Create tournament"])
        UC2(["UC-02 Open a stored tournament"])
        UC3(["UC-03 Edit tournament details"])
        UC4(["UC-04 Manage players"])
        UC5(["UC-05 Start tournament"])
        UC6(["UC-06 Generate next round"])
        UC7(["UC-07 View pairings"])
        UC8(["UC-08 Enter results"])
        UC9(["UC-09 Correct a result"])
        UC10(["UC-10 Withdraw / reinstate"])
        UC11(["UC-11 Add a late entry"])
        UC12(["UC-12 View standings"])
        UC13(["UC-13 Dashboard statistics"])
        UC14(["UC-14 Complete tournament"])
        UC15(["UC-15 View final results"])
        UC16(["UC-16 Decide tie for first"])
        UC17(["UC-17 Print"])
        UC18(["UC-18 Save tournament"])
        UC19(["UC-19 Export / import JSON"])
        UC20(["UC-20 Duplicate tournament"])
        UC21(["UC-21 Delete tournament"])
        UC22(["UC-22 Export PDF / Excel / TRF"])
        VAL(["Validate input"])
    end

    OR --- UC1 & UC2 & UC3 & UC4 & UC19 & UC20 & UC21 & UC22
    AR --- UC2 & UC5 & UC6 & UC7 & UC8 & UC10 & UC12 & UC13 & UC14 & UC15

    UC3 -. include .-> VAL
    UC4 -. include .-> VAL
    UC5 -. include .-> VAL
    UC8 -. include .-> VAL
    UC1 -. include .-> UC18
    UC4 -. include .-> UC18
    UC6 -. include .-> UC18
    UC8 -. include .-> UC18
    UC10 -. include .-> UC18
    UC20 -. include .-> UC18
    UC6 -. extend .-> UC5
    UC9 -. extend .-> UC8
    UC11 -. extend .-> UC4
    UC16 -. extend .-> UC15
    UC17 -. extend .-> UC7
    UC17 -. extend .-> UC12

    UC2 --- FS
    UC18 --- FS
    UC19 --- FS
    UC21 --- FS
    UC22 --- FS
    UC17 --- PR
```

The descriptions of each use case are in [use-cases.md](use-cases.md).
