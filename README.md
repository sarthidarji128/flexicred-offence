# C2 Agent with In-Memory Assembly Execution via AppDomain

A minimal **Command & Control (C2)** proof-of-concept for a .NET Framework 4.x
assignment. A **Python C2 server** sends a compiled C# assembly over TCP to a
**C# C2 agent**, which receives it **byte-for-byte**, loads it into a **child
`AppDomain`**, invokes its entry point via reflection, and then **unloads the
domain** — all without touching disk.

> Academic / lab use only. Run on an isolated student VM.

---

## Architecture

```
┌────────────────────────┐         TCP :12345          ┌───────────────────────────────┐
│  Python C2 (server)    │ ──────────────────────────► │  C# C2 Agent (implant)        │
│                        │       raw PE bytes          │                               │
│  read payload.exe      │                             │  TcpListener.AcceptTcpClient  │
│  sendall(bytes)        │                             │  MemoryStream ← Read loop     │
│  shutdown(SHUT_WR) ────┼── FIN ────────────────────► │  byte[] payload               │
└────────────────────────┘                             │                               │
                                                       │  AppDomain.CreateDomain       │
                                                       │       │                       │
                                                       │       ▼                       │
                                                       │  PayloadDomain                │
                                                       │   AssemblyRunner.Run(bytes)   │
                                                       │     Assembly.Load → Invoke    │
                                                       │       │                       │
                                                       │       ▼                       │
                                                       │  AppDomain.Unload             │
                                                       └───────────────────────────────┘
```

---

## Repository layout

| File | Role |
|---|---|
| `main.py` | C2 server. Reads a compiled assembly and sends it over TCP. |
| `main.cs` | C2 agent. Receives the assembly, executes it in a child `AppDomain`. |
| `payload.cs` | Sample assembly executed by the agent (prints env + its domain). |

Build artifacts (`main.exe`, `payload.exe`) are not committed.

---

## Core concepts

### What is an `AppDomain`?
A **logical, isolated container inside one OS process** that hosts .NET assemblies.
It provides separate type/static state, its own config and base directory, and —
most importantly for this project — **unloadability**: `AppDomain.Unload()`
reclaims every assembly loaded into it, which is impossible for assemblies loaded
into the default domain.

> Since .NET Framework 4.0, `AppDomain` is **not a security sandbox** (CAS was
> removed). Here it is used purely for *isolation* + *clean teardown*.
> `AppDomain.CreateDomain` is unavailable in .NET Core / .NET 5+; the modern
> equivalent is `AssemblyLoadContext`. This project targets **.NET Framework 4.x**.

### Why `MarshalByRefObject`?
Object references cannot cross domain boundaries. A `MarshalByRefObject` stays
in its **home domain**; the caller receives a **transparent proxy** and every
method call is marshalled back to the home domain. This is what allows
`AssemblyRunner.Run()` to execute **inside** `PayloadDomain` rather than in the
agent's default domain.

> **Anti-pattern:** calling `AppDomain.Load(byte[])` from the *parent* domain can
> silently load the assembly into the **default** domain, defeating unload. The
> `MarshalByRefObject` + `CreateInstanceAndUnwrap` pattern avoids that entirely.

### Why read until EOF instead of a fixed length?
TCP is a byte stream with **no message boundaries**, and `NetworkStream` has no
`Length`. The agent therefore reads in a loop until `Read()` returns `0` (EOF).
Python signals EOF with `shutdown(socket.SHUT_WR)`, which sends a TCP **FIN**.

### Why `sendall` on the sender?
`socket.send()` may write fewer bytes than requested. `sendall()` loops until the
entire buffer has been handed to the kernel.

---

## Build & run

### Prerequisites
- Windows with **.NET Framework 4.x** (`csc.exe` on `PATH`)
- Python 3.8+

### 1. Build the agent
```powershell
csc main.cs
```

### 2. Build the payload (any standard C# assembly works)
```powershell
csc /target:exe /out:payload.exe payload.cs
```

### 3. Run
```powershell
# Terminal 1 — agent
.\main.exe

# Terminal 2 — C2 server
python main.py payload.exe
```

---

## Sample output

**Agent (`main.exe`)**
```
C2 Agent listening on port 12345...
[*] Received 3548 bytes of assembly
=== Payload executed ===
Domain     : PayloadDomain
Machine    : STUDENT-VM
User       : NAME
OS         : Microsoft Windows NT 10.0.19045.0
CLR        : 4.0.30319.42000
64-bit proc: True
WorkingDir : C:\Users\NAME\Desktop\offensive

Type 'exit' to quit > hello
You typed: hello
Type 'exit' to quit > exit
=== Payload finished ===
[+] AppDomain unloaded
```

**C2 server (`main.py`)**
```
[*] Loaded 3548 bytes from payload.exe
[*] Connected to localhost:12345
[+] Sent 3548 bytes
[+] Done
```

`Domain : PayloadDomain` is the direct evidence that the payload executed in the
child domain created by `CreateInstanceAndUnwrap`, not in the default domain.

---

## Design notes

### `AppDomain` vs `Process.Start`

| | **AppDomain (this project)** | `Process.Start` |
|---|---|---|
| Isolation | Logical, in-process | Full OS process |
| **Unloadable** | ✅ `AppDomain.Unload` | ❌ must kill process |
| Payload format | Managed .NET assembly only | Any native / managed PE |
| Shares agent's stdin/stdout | ✅ interactive payloads work | ❌ unless redirected |
| Demonstrates the assignment requirement | ✅ | ❌ |

### Zero-loss guarantees
- Sender: `sendall()` — no short writes.
- Receiver: read loop until EOF — no truncation, no size guessing.
- Path: `file → socket → MemoryStream → Assembly.Load(byte[])` — **no encoding
  transform**, no temp file, byte-identical to the original PE.

### One-shot agent
`AcceptTcpClient()` accepts a single connection and the process exits after the
payload finishes. This is deliberate — it keeps the demo deterministic and makes
the `AppDomain` lifecycle easy to observe.

---

## Limitations

- **Managed assemblies only.** `Assembly.Load(byte[])` cannot execute native PE
  files. A native payload would need `Process.Start` (out of scope here).
- **`AppDomain.Unload` can block** if the payload leaves foreground threads
  running; those threads receive `ThreadAbortException`, but a stubborn
  non-terminating loop will delay or hang the unload.
- **.NET Framework only.** `AppDomain.CreateDomain` is unsupported on .NET Core 3.0+.
- **No framing / no authentication.** Any client that connects is trusted. Fine
  for a lab, unacceptable anywhere else.

---

## Security & ethics

This repository is submitted as a **college assignment** and is intended to run
only on the author's own isolated VM. Loading and executing code received over a
network is precisely what real malware does. Do not deploy this on any system you
do not own or have explicit written permission to test.

---

## References

- Microsoft Learn — [`AppDomain` class](https://learn.microsoft.com/dotnet/api/system.appdomain)
- Microsoft Learn — [`MarshalByRefObject`](https://learn.microsoft.com/dotnet/api/system.marshalbyrefobject)
- Microsoft Learn — [`Assembly.Load(Byte[])`](https://learn.microsoft.com/dotnet/api/system.reflection.assembly.load)
- Microsoft Learn — [Application domains in .NET](https://learn.microsoft.com/dotnet/framework/app-domains/application-domains)
