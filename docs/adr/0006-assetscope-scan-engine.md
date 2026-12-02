# ADR 0006: Native scan engine and a PostgreSQL scan queue for AssetScope

Date: 2026-12-01
Status: Accepted (changes the AssetScope plan items "subfinder / dnsx / httpx in Docker" and "Hangfire on PostgreSQL")

## Context
The AssetScope plan proposed ProjectDiscovery's subfinder, dnsx and httpx in locked-down Docker containers, queued
through Hangfire. Before the plan was approved, a native implementation had already been written: passive discovery
from certificate transparency (crt.sh, Cert Spotter) and the domain's own MX/NS records, DNS proof over DNS-over-HTTPS
on two independent resolvers, a light HTTP/HTTPS probe pinned to the proven addresses, and RDAP / port-43 WHOIS. The
development laptop has about 6 GB of usable RAM and the Worker would otherwise need Docker at run time.

## Decision
- **Scanners are C# code in `Infrastructure/Scanning`**, not external tools. Every outbound connection goes through
  `OutboundSafety` (public addresses only, HTTPS for data sources, fixed hosts), so configuration can never point the
  scanner at an internal host. A name becomes an asset only when both resolvers prove it.
- **The queue is the `scanning.scans` table** (same pattern as the e-mail outbox): claim with `FOR UPDATE SKIP LOCKED`,
  a renewable lease (heartbeat every minute), retries with back-off, at most one queued and one running scan per
  organisation and module (unique index + claim condition). The Worker polls it (`ScanProcessingService`) and queues
  daily Auto scans (`AutoScanService`). No Hangfire.
- Decided with the product owner on 2026-12-01: keep native scanners, keep the own queue, Auto scans daily for both
  sub-modules, and queue a first (Onboarding) scan when a domain is verified.

## Consequences
- No Docker or extra package at run time; the scan pipeline is unit-testable and covered by the normal build.
- Fewer passive sources than subfinder. subfinder can be added later as one more `ISubdomainSource` (in a sandboxed
  container, as the plan describes) without changing the queue, findings or API.
- No Hangfire dashboard: the CPanel Scans page (list, steps, cancel, kill switch) is the operator view.
