"use client";

import { useCallback, useEffect, useState } from "react";
import Link from "next/link";
import { api } from "@/lib/api/client";
import {
  BadgeCheck,
  Building2,
  Camera,
  CheckCircle2,
  ExternalLink,
  Flag,
  Home,
  MessageSquare,
  Plus,
  RefreshCw,
  Send,
  ShieldCheck,
  Sparkles,
  UserPlus,
} from "lucide-react";

interface VacantUnitPrompt {
  propertyId: string;
  propertyName: string;
  apartmentId: string;
  unitNumber: string;
  county: string;
  town: string;
  estateOrArea: string;
  monthlyRentKes: number;
  depositAmountKes: number;
  propertyVerificationLevel: number;
  hasRecentDatedVacancyPhotos: boolean;
  hasActiveListing: boolean;
  existingListingId?: string;
  existingListingStatus?: string;
}

interface MooveinnListing {
  id: string;
  source: string | number;
  status: string | number;
  propertyId?: string;
  apartmentId?: string;
  standaloneListerId?: string;
  contactPhoneE164: string;
  contactName: string;
  title: string;
  description?: string;
  county: string;
  town: string;
  estateOrArea: string;
  unitNumberLabel?: string;
  bedrooms: number;
  monthlyRentKes: number;
  depositKes: number;
  waterBillingSummary: string;
  verificationLevel: number;
  verificationBadge: string;
  hasDatedVacancyPhotos: boolean;
  suggestedByName?: string;
  expiresAtUtc?: string;
  reportCount: number;
}

interface MooveinnEnquiry {
  id: string;
  listingId: string;
  listingTitle: string;
  propertyId?: string;
  apartmentId?: string;
  unitNumberLabel?: string;
  prospectName: string;
  prospectPhoneE164: string;
  preferredMoveInDateUtc?: string;
  message: string;
  status: string | number;
  internalNotes?: string;
  createdAt: string;
}

interface StandaloneLister {
  id: string;
  phoneE164: string;
  fullName: string;
  hasLinkedMajiLedgerRecord: boolean;
  idCheckPassed: boolean;
  idNumberMasked?: string;
  firstListingApproved: boolean;
  isSuspendedForReview: boolean;
  reportCount: number;
  invitedToMajiLedgerAtUtc?: string;
}

interface DashboardOverview {
  vacantUnitsPrompt: VacantUnitPrompt[];
  caretakerSuggestions: MooveinnListing[];
  myListings: MooveinnListing[];
  pendingStandaloneReviews: MooveinnListing[];
  reportedListings: MooveinnListing[];
  standaloneListers: StandaloneLister[];
  enquiries: MooveinnEnquiry[];
  configuredExpiryDays: number;
}

export default function MooveinnDashboardPage() {
  const [data, setData] = useState<DashboardOverview | null>(null);
  const [loading, setLoading] = useState(true);
  const [tab, setTab] = useState<"vacants" | "suggestions" | "listings" | "enquiries" | "moderation">("vacants");
  const [notice, setNotice] = useState<{ kind: "ok" | "err"; text: string } | null>(null);
  const [busy, setBusy] = useState(false);

  // Publish modal state
  const [targetUnit, setTargetUnit] = useState<VacantUnitPrompt | null>(null);
  const [pubTitle, setPubTitle] = useState("");
  const [pubBedrooms, setPubBedrooms] = useState("1");
  const [pubRent, setPubRent] = useState("");
  const [pubDeposit, setPubDeposit] = useState("");
  const [pubWater, setPubWater] = useState("MajiLedger Prepaid Water Meter");
  const [pubDesc, setPubDesc] = useState("");
  const [pubPhotos, setPubPhotos] = useState<string[]>([]);

  const load = useCallback(async () => {
    setLoading(true);
    try {
      const res = await api.get<DashboardOverview>("/api/v1/mooveinn/dashboard/overview");
      setData(res);
    } catch (err: unknown) {
      setNotice({ kind: "err", text: err instanceof Error ? err.message : "Failed to load Mooveinn workspace." });
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    load();
  }, [load]);

  function openPublishModal(unit: VacantUnitPrompt) {
    setTargetUnit(unit);
    setPubTitle(`${unit.propertyName} · Unit ${unit.unitNumber}`);
    setPubRent(String(unit.monthlyRentKes || 0));
    setPubDeposit(String(unit.depositAmountKes || 0));
    setPubDesc(`Clean vacant unit at ${unit.estateOrArea}, ${unit.town}.`);
    setPubPhotos([]);
  }

  function handlePhotoFiles(files: FileList | null) {
    if (!files) return;
    Array.from(files).slice(0, 4).forEach((f) => {
      const reader = new FileReader();
      reader.onload = () => {
        if (typeof reader.result === "string") setPubPhotos((p) => [...p.slice(0, 3), reader.result as string]);
      };
      reader.readAsDataURL(f);
    });
  }

  async function handlePublishUnit(e: React.FormEvent) {
    e.preventDefault();
    if (!targetUnit) return;
    setBusy(true);
    try {
      const created = await api.post<MooveinnListing>("/api/v1/mooveinn/dashboard/listings", {
        propertyId: targetUnit.propertyId,
        apartmentId: targetUnit.apartmentId,
        title: pubTitle,
        description: pubDesc,
        bedrooms: Number(pubBedrooms) || 1,
        monthlyRentKes: Number(pubRent) || 0,
        depositKes: Number(pubDeposit) || 0,
        waterBillingSummary: pubWater,
        photoDataUrls: pubPhotos,
      });
      setNotice({
        kind: "ok",
        text: String(created.status) === "PendingReview" || created.status === 2
          ? `Unit ${targetUnit.unitNumber} submitted as a Caretaker suggestion for landlord approval.`
          : `Unit ${targetUnit.unitNumber} is now live on Mooveinn (${created.verificationBadge})!`,
      });
      setTargetUnit(null);
      await load();
    } catch (err: unknown) {
      setNotice({ kind: "err", text: err instanceof Error ? err.message : "Could not publish vacancy." });
    } finally {
      setBusy(false);
    }
  }

  async function handleApproveSuggestion(id: string, approve: boolean) {
    setBusy(true);
    try {
      await api.post(`/api/v1/mooveinn/dashboard/listings/${id}/approve-suggestion`, { approve });
      setNotice({ kind: "ok", text: approve ? "Caretaker suggestion approved and published live!" : "Suggestion declined." });
      await load();
    } catch (err: unknown) {
      setNotice({ kind: "err", text: err instanceof Error ? err.message : "Action failed." });
    } finally {
      setBusy(false);
    }
  }

  async function handleModerateStandalone(id: string, approve: boolean) {
    setBusy(true);
    try {
      await api.post(`/api/v1/mooveinn/dashboard/listings/${id}/moderate`, { approve });
      setNotice({ kind: "ok", text: approve ? "Standalone listing approved and live on Mooveinn!" : "Listing suspended." });
      await load();
    } catch (err: unknown) {
      setNotice({ kind: "err", text: err instanceof Error ? err.message : "Moderation failed." });
    } finally {
      setBusy(false);
    }
  }

  async function handleRenewOrClose(id: string, closeTenantPlaced: boolean) {
    setBusy(true);
    try {
      await api.post(`/api/v1/mooveinn/listings/${id}/renew-or-close?closeTenantPlaced=${closeTenantPlaced}`, {});
      setNotice({ kind: "ok", text: closeTenantPlaced ? "Listing closed." : "Listing renewed for 30 days!" });
      await load();
    } catch (err: unknown) {
      setNotice({ kind: "err", text: err instanceof Error ? err.message : "Action failed." });
    } finally {
      setBusy(false);
    }
  }

  async function handleEnquiryStatus(id: string, status: string) {
    setBusy(true);
    try {
      await api.post(`/api/v1/mooveinn/dashboard/enquiries/${id}/status`, { status });
      setNotice({ kind: "ok", text: `Enquiry updated to ${status}.` });
      await load();
    } catch (err: unknown) {
      setNotice({ kind: "err", text: err instanceof Error ? err.message : "Could not update enquiry." });
    } finally {
      setBusy(false);
    }
  }

  async function handleInviteLister(listerId: string) {
    setBusy(true);
    try {
      await api.post(`/api/v1/mooveinn/dashboard/listers/${listerId}/invite`, {});
      setNotice({ kind: "ok", text: "SMS invite to join MajiLedger Free sent!" });
      await load();
    } catch (err: unknown) {
      setNotice({ kind: "err", text: err instanceof Error ? err.message : "Invite failed." });
    } finally {
      setBusy(false);
    }
  }

  const tabs = [
    { key: "vacants", label: `Vacant Units (${data?.vacantUnitsPrompt.length ?? 0})` },
    { key: "suggestions", label: `Caretaker Suggestions (${data?.caretakerSuggestions.length ?? 0})` },
    { key: "listings", label: `Listings (${data?.myListings.length ?? 0})` },
    { key: "enquiries", label: `Enquiries (${data?.enquiries.length ?? 0})` },
    { key: "moderation", label: `Standalone Review & Reports (${(data?.pendingStandaloneReviews.length ?? 0) + (data?.reportedListings.length ?? 0)})` },
  ] as const;

  return (
    <div style={{ padding: "24px", maxWidth: 1200, margin: "0 auto", display: "flex", flexDirection: "column", gap: 20 }}>
      {/* Header */}
      <div style={{ background: "var(--ml-navy)", color: "#fff", borderRadius: 18, padding: "22px 24px", display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 14 }}>
        <div>
          <div style={{ fontSize: 12, fontWeight: 700, letterSpacing: "0.08em", color: "#F2A93B", textTransform: "uppercase" }}>
            MOOVEINN SYNCHRONIZED VACANCY ENGINE
          </div>
          <h1 style={{ margin: "4px 0 6px", fontSize: 26, fontWeight: 800 }}>Mooveinn Listings &amp; Enquiries</h1>
          <p style={{ margin: 0, color: "#C9D6E5", fontSize: 13 }}>
            Publish vacant MajiLedger units in one click, review caretaker suggestions, receive enquiries directly here, and auto-close when tenants move in.
          </p>
        </div>
        <Link
          href="/mooveinn"
          target="_blank"
          style={{ background: "#F2A93B", color: "#0B2545", padding: "10px 16px", borderRadius: 10, fontWeight: 700, fontSize: 13, textDecoration: "none", display: "inline-flex", alignItems: "center", gap: 6 }}
        >
          Open Public Mooveinn <ExternalLink size={14} />
        </Link>
      </div>

      {notice && (
        <div style={{ padding: "12px 16px", borderRadius: 12, background: notice.kind === "ok" ? "var(--ml-success-bg)" : "var(--ml-danger-bg)", color: notice.kind === "ok" ? "var(--ml-success)" : "var(--ml-danger)", fontWeight: 600, fontSize: 13, display: "flex", justifyContent: "space-between" }}>
          <span>{notice.text}</span>
          <button type="button" onClick={() => setNotice(null)} style={{ background: "none", border: "none", cursor: "pointer", fontWeight: 700 }}>✕</button>
        </div>
      )}

      {/* Tabs */}
      <div style={{ display: "flex", flexWrap: "wrap", gap: 8 }}>
        {tabs.map((t) => (
          <button
            key={t.key}
            type="button"
            onClick={() => setTab(t.key)}
            style={{
              padding: "9px 14px",
              borderRadius: 10,
              border: tab === t.key ? "1.5px solid #F2A93B" : "1px solid var(--ml-border)",
              background: tab === t.key ? "#0B2545" : "var(--ml-surface)",
              color: tab === t.key ? "#fff" : "var(--ml-text-primary)",
              fontWeight: 700,
              fontSize: 13,
              cursor: "pointer",
            }}
          >
            {t.label}
          </button>
        ))}
      </div>

      {loading ? (
        <div style={{ background: "var(--ml-surface)", borderRadius: 16, padding: 36, textAlign: "center", color: "var(--ml-text-secondary)" }}>
          Loading Mooveinn vacancies &amp; enquiries...
        </div>
      ) : !data ? null : (
        <>
          {/* 1. Vacant Units Prompt */}
          {tab === "vacants" && (
            <div style={{ background: "var(--ml-surface)", borderRadius: 16, border: "1px solid var(--ml-border)", padding: 20, display: "flex", flexDirection: "column", gap: 12 }}>
              <div style={{ fontWeight: 800, fontSize: 16 }}>Empty Units Ready to List on Mooveinn</div>
              {data.vacantUnitsPrompt.length === 0 ? (
                <div style={{ color: "var(--ml-text-secondary)", fontSize: 13 }}>All units across your properties are currently occupied.</div>
              ) : (
                data.vacantUnitsPrompt.map((u) => (
                  <div key={u.apartmentId} style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 12, padding: "12px 14px", borderRadius: 12, background: "var(--ml-surface-soft)", border: "1px solid var(--ml-border)" }}>
                    <div>
                      <div style={{ fontWeight: 800, fontSize: 14 }}>{u.propertyName} · Unit {u.unitNumber}</div>
                      <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>
                        {u.estateOrArea}, {u.town} ({u.county}) · KES {u.monthlyRentKes.toLocaleString()}/mo · Verification Level {u.propertyVerificationLevel}
                        {u.hasRecentDatedVacancyPhotos ? " · Dated photos attached" : ""}
                      </div>
                    </div>
                    {u.hasActiveListing ? (
                      <span style={{ padding: "5px 12px", borderRadius: 999, fontSize: 12, fontWeight: 700, background: "var(--ml-success-bg)", color: "var(--ml-success)" }}>
                        Listed ({u.existingListingStatus})
                      </span>
                    ) : (
                      <button
                        type="button"
                        onClick={() => openPublishModal(u)}
                        style={{ padding: "8px 14px", borderRadius: 9, border: "none", background: "#F2A93B", color: "#0B2545", fontWeight: 700, fontSize: 13, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 6 }}
                      >
                        <Sparkles size={14} /> List it on Mooveinn?
                      </button>
                    )}
                  </div>
                ))
              )}
            </div>
          )}

          {/* 2. Caretaker Suggestions */}
          {tab === "suggestions" && (
            <div style={{ background: "var(--ml-surface)", borderRadius: 16, border: "1px solid var(--ml-border)", padding: 20, display: "flex", flexDirection: "column", gap: 12 }}>
              <div style={{ fontWeight: 800, fontSize: 16 }}>Caretaker Vacancy Suggestions awaiting Approval</div>
              {data.caretakerSuggestions.length === 0 ? (
                <div style={{ color: "var(--ml-text-secondary)", fontSize: 13 }}>No pending caretaker suggestions.</div>
              ) : (
                data.caretakerSuggestions.map((s) => (
                  <div key={s.id} style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 10, padding: 14, borderRadius: 12, background: "#FDF0DA", border: "1px solid #F2A93B" }}>
                    <div>
                      <div style={{ fontWeight: 800 }}>{s.title} · KES {s.monthlyRentKes.toLocaleString()}/mo</div>
                      <div style={{ fontSize: 12, color: "#9A5A0B" }}>Suggested by {s.suggestedByName || "Caretaker"} · {s.verificationBadge}</div>
                    </div>
                    <div style={{ display: "flex", gap: 8 }}>
                      <button type="button" disabled={busy} onClick={() => handleApproveSuggestion(s.id, true)} style={{ padding: "8px 14px", borderRadius: 8, border: "none", background: "#1F7A4D", color: "#fff", fontWeight: 700, fontSize: 12, cursor: "pointer" }}>
                        Approve &amp; Go Live
                      </button>
                      <button type="button" disabled={busy} onClick={() => handleApproveSuggestion(s.id, false)} style={{ padding: "8px 14px", borderRadius: 8, border: "1px solid #B42318", background: "#fff", color: "#B42318", fontWeight: 700, fontSize: 12, cursor: "pointer" }}>
                        Decline
                      </button>
                    </div>
                  </div>
                ))
              )}
            </div>
          )}

          {/* 3. Synced + Linked Listings */}
          {tab === "listings" && (
            <div style={{ background: "var(--ml-surface)", borderRadius: 16, border: "1px solid var(--ml-border)", padding: 20, display: "flex", flexDirection: "column", gap: 12 }}>
              <div style={{ fontWeight: 800, fontSize: 16 }}>Synced &amp; Phone-Linked Listings</div>
              {data.myListings.length === 0 ? (
                <div style={{ color: "var(--ml-text-secondary)", fontSize: 13 }}>No Mooveinn listings published yet.</div>
              ) : (
                data.myListings.map((l) => (
                  <div key={l.id} style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 10, padding: 14, borderRadius: 12, background: "var(--ml-surface-soft)", border: "1px solid var(--ml-border)" }}>
                    <div>
                      <div style={{ fontWeight: 800, fontSize: 14 }}>{l.title} · KES {l.monthlyRentKes.toLocaleString()}/mo</div>
                      <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>
                        Source: <strong>{l.source}</strong> · Status: <strong>{l.status}</strong> · {l.verificationBadge}
                        {l.expiresAtUtc ? ` · Expires ${new Date(l.expiresAtUtc).toLocaleDateString()}` : ""}
                      </div>
                    </div>
                    <div style={{ display: "flex", gap: 8 }}>
                      <button type="button" disabled={busy} onClick={() => handleRenewOrClose(l.id, false)} style={{ padding: "7px 12px", borderRadius: 8, border: "1px solid var(--ml-border)", background: "var(--ml-surface)", fontWeight: 700, fontSize: 12, cursor: "pointer" }}>
                        Renew +30d
                      </button>
                      <button type="button" disabled={busy} onClick={() => handleRenewOrClose(l.id, true)} style={{ padding: "7px 12px", borderRadius: 8, border: "none", background: "#0B2545", color: "#fff", fontWeight: 700, fontSize: 12, cursor: "pointer" }}>
                        Close (Tenant Placed)
                      </button>
                    </div>
                  </div>
                ))
              )}
            </div>
          )}

          {/* 4. House-Hunter Enquiries into MajiLedger */}
          {tab === "enquiries" && (
            <div style={{ background: "var(--ml-surface)", borderRadius: 16, border: "1px solid var(--ml-border)", padding: 20, display: "flex", flexDirection: "column", gap: 12 }}>
              <div style={{ fontWeight: 800, fontSize: 16 }}>Mooveinn House-Hunter Enquiries</div>
              {data.enquiries.length === 0 ? (
                <div style={{ color: "var(--ml-text-secondary)", fontSize: 13 }}>No Mooveinn enquiries yet.</div>
              ) : (
                data.enquiries.map((e) => (
                  <div key={e.id} style={{ padding: 14, borderRadius: 12, background: "var(--ml-surface-soft)", border: "1px solid var(--ml-border)", display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 10 }}>
                    <div>
                      <div style={{ fontWeight: 800, fontSize: 14 }}>{e.prospectName} ({e.prospectPhoneE164}) → {e.listingTitle}</div>
                      <div style={{ fontSize: 13, color: "var(--ml-text-secondary)", margin: "4px 0" }}>{e.message}</div>
                      <div style={{ fontSize: 11, color: "var(--ml-text-dim)" }}>
                        Status: <strong>{e.status}</strong> · Received {new Date(e.createdAt).toLocaleString()}
                      </div>
                    </div>
                    <div style={{ display: "flex", gap: 6, flexWrap: "wrap" }}>
                      <button type="button" onClick={() => handleEnquiryStatus(e.id, "ViewingScheduled")} style={{ padding: "6px 10px", borderRadius: 8, border: "1px solid var(--ml-border)", background: "var(--ml-surface)", fontWeight: 700, fontSize: 12, cursor: "pointer" }}>
                        Schedule Viewing
                      </button>
                      <Link href="/dashboard/landlord/tenants" style={{ padding: "6px 10px", borderRadius: 8, background: "#F2A93B", color: "#0B2545", fontWeight: 700, fontSize: 12, textDecoration: "none" }}>
                        Add Tenant (Auto-Closes)
                      </Link>
                    </div>
                  </div>
                ))
              )}
            </div>
          )}

          {/* 5. Compliance First-Listing Review, Reports & Invite Standalone Listers */}
          {tab === "moderation" && (
            <div style={{ display: "flex", flexDirection: "column", gap: 16 }}>
              <div style={{ background: "var(--ml-surface)", borderRadius: 16, border: "1px solid var(--ml-border)", padding: 20, display: "flex", flexDirection: "column", gap: 10 }}>
                <div style={{ fontWeight: 800, fontSize: 16 }}>Standalone First-Listing Compliance Reviews ({data.pendingStandaloneReviews.length})</div>
                {data.pendingStandaloneReviews.length === 0 ? (
                  <div style={{ fontSize: 13, color: "var(--ml-text-secondary)" }}>No standalone first listings awaiting review.</div>
                ) : (
                  data.pendingStandaloneReviews.map((l) => (
                    <div key={l.id} style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 10, padding: 12, borderRadius: 10, background: "#FDF0DA" }}>
                      <div>
                        <div style={{ fontWeight: 800 }}>{l.title} · {l.county} ({l.contactName}, {l.contactPhoneE164})</div>
                        <div style={{ fontSize: 12, color: "#9A5A0B" }}>{l.verificationBadge} · Rent KES {l.monthlyRentKes.toLocaleString()}</div>
                      </div>
                      <div style={{ display: "flex", gap: 8 }}>
                        <button type="button" onClick={() => handleModerateStandalone(l.id, true)} style={{ padding: "7px 12px", borderRadius: 8, border: "none", background: "#1F7A4D", color: "#fff", fontWeight: 700, fontSize: 12, cursor: "pointer" }}>
                          Approve First Listing
                        </button>
                        <button type="button" onClick={() => handleModerateStandalone(l.id, false)} style={{ padding: "7px 12px", borderRadius: 8, border: "none", background: "#B42318", color: "#fff", fontWeight: 700, fontSize: 12, cursor: "pointer" }}>
                          Decline
                        </button>
                      </div>
                    </div>
                  ))
                )}
              </div>

              <div style={{ background: "var(--ml-surface)", borderRadius: 16, border: "1px solid var(--ml-border)", padding: 20, display: "flex", flexDirection: "column", gap: 10 }}>
                <div style={{ fontWeight: 800, fontSize: 16 }}>Standalone Listers — Invite to MajiLedger ({data.standaloneListers.length})</div>
                {data.standaloneListers.map((p) => (
                  <div key={p.id} style={{ display: "flex", justifyContent: "space-between", alignItems: "center", flexWrap: "wrap", gap: 10, padding: 12, borderRadius: 10, background: "var(--ml-surface-soft)" }}>
                    <div>
                      <div style={{ fontWeight: 800 }}>{p.fullName} ({p.phoneE164})</div>
                      <div style={{ fontSize: 12, color: "var(--ml-text-secondary)" }}>
                        {p.idCheckPassed ? `ID Verified (${p.idNumberMasked})` : "Pending ID Check"} ·
                        {p.hasLinkedMajiLedgerRecord ? " Phone linked to MajiLedger" : " Standalone only"} · Reports: {p.reportCount}
                      </div>
                    </div>
                    {!p.hasLinkedMajiLedgerRecord && (
                      <button type="button" disabled={busy} onClick={() => handleInviteLister(p.id)} style={{ padding: "7px 12px", borderRadius: 8, border: "none", background: "#0B2545", color: "#fff", fontWeight: 700, fontSize: 12, cursor: "pointer", display: "inline-flex", alignItems: "center", gap: 5 }}>
                        <Send size={12} /> {p.invitedToMajiLedgerAtUtc ? "Re-send Invite SMS" : "Invite to MajiLedger Free"}
                      </button>
                    )}
                  </div>
                ))}
              </div>
            </div>
          )}
        </>
      )}

      {/* Modal: Publish Vacant MajiLedger Unit */}
      {targetUnit && (
        <div style={{ position: "fixed", inset: 0, background: "rgba(7,26,51,0.65)", display: "flex", alignItems: "center", justifyContent: "center", zIndex: 50, padding: 16 }}>
          <form onSubmit={handlePublishUnit} style={{ background: "var(--ml-surface)", color: "var(--ml-text-primary)", borderRadius: 18, maxWidth: 480, width: "100%", padding: 24, display: "flex", flexDirection: "column", gap: 12 }}>
            <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
              <h3 style={{ margin: 0, fontSize: 18, fontWeight: 800 }}>List {targetUnit.propertyName} · Unit {targetUnit.unitNumber}</h3>
              <button type="button" onClick={() => setTargetUnit(null)} style={{ background: "none", border: "none", fontSize: 18, cursor: "pointer" }}>✕</button>
            </div>
            <input required value={pubTitle} onChange={(e) => setPubTitle(e.target.value)} placeholder="Listing title" style={{ padding: 10, borderRadius: 10, border: "1px solid var(--ml-border)" }} />
            <div style={{ display: "grid", gridTemplateColumns: "1fr 1fr", gap: 8 }}>
              <input type="number" min={0} placeholder="Bedrooms" value={pubBedrooms} onChange={(e) => setPubBedrooms(e.target.value)} style={{ padding: 10, borderRadius: 10, border: "1px solid var(--ml-border)" }} />
              <input type="number" min={0} placeholder="Rent KES" value={pubRent} onChange={(e) => setPubRent(e.target.value)} style={{ padding: 10, borderRadius: 10, border: "1px solid var(--ml-border)" }} />
              <input type="number" min={0} placeholder="Deposit KES" value={pubDeposit} onChange={(e) => setPubDeposit(e.target.value)} style={{ padding: 10, borderRadius: 10, border: "1px solid var(--ml-border)" }} />
              <input placeholder="Water billing" value={pubWater} onChange={(e) => setPubWater(e.target.value)} style={{ padding: 10, borderRadius: 10, border: "1px solid var(--ml-border)" }} />
            </div>
            <textarea rows={3} placeholder="Unit description" value={pubDesc} onChange={(e) => setPubDesc(e.target.value)} style={{ padding: 10, borderRadius: 10, border: "1px solid var(--ml-border)" }} />
            <label style={{ padding: "8px 12px", borderRadius: 8, border: "1px dashed #6F8AA8", fontSize: 12, fontWeight: 700, cursor: "pointer", display: "flex", alignItems: "center", gap: 6 }}>
              <Camera size={14} /> Attach Dated Vacancy Photos ({pubPhotos.length})
              <input type="file" accept="image/*" multiple onChange={(e) => handlePhotoFiles(e.target.files)} style={{ display: "none" }} />
            </label>
            <button type="submit" disabled={busy} style={{ padding: "11px 16px", borderRadius: 10, border: "none", background: "#F2A93B", color: "#0B2545", fontWeight: 700, cursor: "pointer" }}>
              Publish to Mooveinn ({data?.configuredExpiryDays ?? 30}-Day Sync)
            </button>
          </form>
        </div>
      )}
    </div>
  );
}
