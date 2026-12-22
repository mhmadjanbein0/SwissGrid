# Use-case diagram (SwissGrid 2.2)

What the organizer and the arbiter can do in SwissGrid. Each use case is described in [use-cases.md](use-cases.md).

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
