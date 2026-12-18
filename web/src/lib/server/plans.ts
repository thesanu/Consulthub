import "server-only";
import { GATEWAY_URL } from "@/lib/server/session";
import type { Plan } from "@/lib/types";

const fallback: Plan[] = [
  { id: "free", name: "Free", description: "Try the Career Guide with a small daily allowance.", pricePaise: 0, currency: "INR", durationDays: 36500, isActive: true, sortOrder: 0,
    entitlements: { dailyMessages: 10, monthlyReports: 0, consultants: ["career"], chatModel: "", reportModel: "", maxReplyTokens: 700, historyMessages: 12 } },
  { id: "plus", name: "Plus", description: "All consultants, more daily messages and monthly roadmap reports.", pricePaise: 19900, currency: "INR", durationDays: 30, isActive: true, sortOrder: 1,
    entitlements: { dailyMessages: 100, monthlyReports: 3, consultants: ["career", "student", "job_switch"], chatModel: "", reportModel: "", maxReplyTokens: 900, historyMessages: 16 } },
  { id: "pro", name: "Pro", description: "Highest limits and the most reports, for serious planning.", pricePaise: 49900, currency: "INR", durationDays: 30, isActive: true, sortOrder: 2,
    entitlements: { dailyMessages: 300, monthlyReports: 12, consultants: ["career", "student", "job_switch"], chatModel: "", reportModel: "", maxReplyTokens: 1200, historyMessages: 24 } },
];

/** Public plans for the marketing pages. Falls back to a built-in copy if the API is unreachable, and refreshes every 5 minutes. */
export async function getPublicPlans(): Promise<Plan[]> {
  try {
    const res = await fetch(`${GATEWAY_URL}/api/billing/plans`, { next: { revalidate: 300 } });
    if (!res.ok) return fallback;
    const plans = (await res.json()) as Plan[];
    return plans.length > 0 ? plans : fallback;
  } catch {
    return fallback;
  }
}
