"use client";
import { useState } from "react";
import { ApiError, api } from "@/lib/api";
import { useApi } from "@/lib/hooks";
import { useUser } from "@/components/UserContext";
import type { CheckoutResponse, CouponPreview, Payment, Plan, SubscriptionInfo } from "@/lib/types";
import { Alert, Badge, Button, Card, Input, Loading, PageTitle } from "@/components/ui";
import { rupees, shortDate } from "@/lib/format";

declare global {
  interface Window {
    Razorpay?: new (options: Record<string, unknown>) => { open: () => void; on: (event: string, cb: () => void) => void };
  }
}

function loadRazorpay(): Promise<boolean> {
  return new Promise((resolve) => {
    if (window.Razorpay) return resolve(true);
    const script = document.createElement("script");
    script.src = "https://checkout.razorpay.com/v1/checkout.js";
    script.onload = () => resolve(true);
    script.onerror = () => resolve(false);
    document.body.appendChild(script);
  });
}

export default function Plans() {
  const user = useUser();
  const plans = useApi<Plan[]>("billing/plans");
  const sub = useApi<SubscriptionInfo>("billing/me/subscription");
  const payments = useApi<Payment[]>("billing/me/payments");
  const [coupon, setCoupon] = useState("");
  const [preview, setPreview] = useState<{ planId: string; result: CouponPreview } | null>(null);
  const [busyPlan, setBusyPlan] = useState<string | null>(null);
  const [mockOrder, setMockOrder] = useState<CheckoutResponse | null>(null);
  const [message, setMessage] = useState<{ kind: "ok" | "error"; text: string } | null>(null);

  const refresh = async () => { await Promise.all([sub.reload(), payments.reload()]); };

  async function checkCoupon(planId: string) {
    setMessage(null);
    try { setPreview({ planId, result: await api<CouponPreview>("billing/coupons/validate", { body: { code: coupon, planId } }) }); }
    catch (e) { setMessage({ kind: "error", text: e instanceof Error ? e.message : "Could not check the coupon." }); }
  }

  async function buy(plan: Plan) {
    setBusyPlan(plan.id); setMessage(null); setMockOrder(null);
    try {
      const order = await api<CheckoutResponse>("billing/checkout", { body: { planId: plan.id, couponCode: coupon.trim() || null } });
      if (order.activated) { setMessage({ kind: "ok", text: `${order.planName} is now active.` }); await refresh(); return; }
      if (order.provider === "mock") { setMockOrder(order); return; }

      if (!(await loadRazorpay()) || !window.Razorpay) throw new ApiError(0, "razorpay_blocked", "Could not load the payment window. Check your connection and try again.");
      const checkout = new window.Razorpay({
        key: order.keyId, amount: order.amountPaise, currency: order.currency, name: "ConsultHub",
        description: `${order.planName} plan`, order_id: order.providerOrderId,
        prefill: { name: user.fullName, email: user.email }, theme: { color: "#0e7c7b" },
        handler: async (r: { razorpay_payment_id: string; razorpay_signature: string }) => {
          try {
            await api("billing/checkout/verify", { body: { orderId: order.orderId, razorpayPaymentId: r.razorpay_payment_id, razorpaySignature: r.razorpay_signature } });
            setMessage({ kind: "ok", text: `Payment received. ${order.planName} is now active.` });
            await refresh();
          } catch (e) { setMessage({ kind: "error", text: e instanceof Error ? e.message : "We could not verify the payment. If money was deducted, it will be reconciled automatically." }); }
        },
      });
      checkout.open();
    } catch (e) { setMessage({ kind: "error", text: e instanceof Error ? e.message : "Could not start checkout." }); }
    finally { setBusyPlan(null); }
  }

  async function confirmMock() {
    if (!mockOrder) return;
    try {
      await api("billing/checkout/mock-confirm", { body: { orderId: mockOrder.orderId } });
      setMockOrder(null); setMessage({ kind: "ok", text: "Test payment confirmed. Plan activated." }); await refresh();
    } catch (e) { setMessage({ kind: "error", text: e instanceof Error ? e.message : "Could not confirm." }); }
  }

  const current = sub.data?.planId ?? "free";
  return (
    <div className="space-y-8">
      <PageTitle title="Plans" subtitle="Start free. Upgrade when you want more conversations and personalised reports." />
      {message && <Alert kind={message.kind}>{message.text}</Alert>}
      {mockOrder && (
        <Alert kind="info">
          <strong>Test mode:</strong> no real payment gateway is configured. Order for {mockOrder.planName} ({rupees(mockOrder.amountPaise)}).{" "}
          <button onClick={confirmMock} className="font-medium underline">Confirm test payment</button>
        </Alert>
      )}

      <div className="flex flex-wrap items-center gap-2">
        <Input placeholder="Coupon code" aria-label="Coupon code" value={coupon} onChange={(e) => { setCoupon(e.target.value); setPreview(null); }} className="max-w-48 uppercase" />
        <span className="text-sm text-muted">Enter a code, then press Apply on a plan.</span>
      </div>

      {plans.loading ? <Loading /> : (
        <div className="grid gap-4 md:grid-cols-3">
          {plans.data?.map((p) => {
            const isCurrent = p.id === current;
            const result = preview?.planId === p.id ? preview.result : null;
            return (
              <Card key={p.id} className={isCurrent ? "border-brand ring-1 ring-brand" : ""}>
                <div className="flex items-center justify-between"><h2 className="text-xl font-semibold">{p.name}</h2>{isCurrent && <Badge tone="brand">Current</Badge>}</div>
                <p className="mt-2 font-serif text-3xl">
                  {p.pricePaise === 0 ? "Free" : result?.valid ? <><span className="mr-2 text-lg text-muted line-through">{rupees(p.pricePaise)}</span>{rupees(result.finalPricePaise)}</> : rupees(p.pricePaise)}
                  {p.pricePaise > 0 && <span className="text-sm text-muted"> / {p.durationDays} days</span>}
                </p>
                <p className="mt-2 text-sm text-muted">{p.description}</p>
                <ul className="mt-4 space-y-1 text-sm">
                  <li>{p.entitlements.dailyMessages} messages per day</li>
                  <li>{p.entitlements.monthlyReports > 0 ? `${p.entitlements.monthlyReports} reports per month` : "No reports"}</li>
                  <li>{p.entitlements.consultants.length} consultant{p.entitlements.consultants.length > 1 ? "s" : ""}</li>
                  {p.entitlements.webResearch && <li>Live web research</li>}
                  {p.entitlements.voice && <li>Voice conversations</li>}
                </ul>
                {result && <p className={`mt-3 text-sm ${result.valid ? "text-ok" : "text-danger"}`}>{result.valid ? (result.trialDays > 0 ? `Coupon applied: ${result.trialDays}-day free trial` : "Coupon applied") : result.message}</p>}
                {p.pricePaise > 0 && (
                  <div className="mt-4 flex gap-2">
                    <Button onClick={() => buy(p)} loading={busyPlan === p.id} disabled={isCurrent}>{isCurrent ? "Current plan" : "Choose"}</Button>
                    {coupon.trim() && <Button variant="secondary" onClick={() => checkCoupon(p.id)}>Apply</Button>}
                  </div>
                )}
              </Card>
            );
          })}
        </div>
      )}
      <p className="text-xs text-muted">Plans are prepaid for the period shown and do not renew automatically. Buying a new plan replaces your current one immediately; unused time is not carried over.</p>

      <section>
        <h2 className="mb-3 text-xl font-semibold">Payment history</h2>
        {payments.data && payments.data.length > 0 ? (
          <div className="overflow-x-auto rounded-xl border border-line bg-surface">
            <table className="w-full text-left text-sm">
              <thead className="bg-paper text-muted"><tr><th className="px-4 py-2">Date</th><th className="px-4 py-2">Plan</th><th className="px-4 py-2">Amount</th><th className="px-4 py-2">Status</th><th className="px-4 py-2">Invoice</th></tr></thead>
              <tbody>{payments.data.map((p) => (
                <tr key={p.id} className="border-t border-line"><td className="px-4 py-2">{shortDate(p.paidAt ?? p.createdAt)}</td><td className="px-4 py-2 capitalize">{p.planId}</td><td className="px-4 py-2">{rupees(p.amountPaise)}</td><td className="px-4 py-2 capitalize">{p.status}</td><td className="px-4 py-2">{p.invoiceNumber ?? "-"}</td></tr>
              ))}</tbody>
            </table>
          </div>
        ) : <p className="text-sm text-muted">No payments yet.</p>}
      </section>
    </div>
  );
}
