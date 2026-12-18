export type Role =
  | "individual" | "student" | "parent" | "college_admin" | "organization_admin" | "expert" | "super_admin";

export interface User { id: string; email: string; fullName: string; role: Role; emailVerified: boolean; createdAt: string; phone?: string | null; phoneVerified?: boolean }

export interface IntakeQuestion { id: string; label: string; type: "text" | "select"; options?: string[] | null; required: boolean }
export interface Consultant { id: string; name: string; tagline: string; description: string; intake: IntakeQuestion[] }

export interface Entitlements {
  dailyMessages: number; monthlyReports: number; consultants: string[];
  chatModel: string; reportModel: string; maxReplyTokens: number; historyMessages: number;
  webResearch?: boolean; voice?: boolean;
}
export interface Plan {
  id: string; name: string; description: string; pricePaise: number; currency: string; durationDays: number;
  entitlements: Entitlements; isActive: boolean; sortOrder: number;
}
export interface SubscriptionInfo {
  planId: string; planName: string; status: string; startedAt: string | null; expiresAt: string | null;
  entitlements: Entitlements; usage: { messagesToday: number; reportsThisMonth: number };
}
export interface CheckoutResponse {
  orderId: string; activated: boolean; provider: string; providerOrderId: string | null; keyId: string | null;
  amountPaise: number; listPricePaise: number; currency: string; planName: string;
}
export interface CouponPreview { valid: boolean; errorCode: string | null; message: string | null; finalPricePaise: number; trialDays: number }
export interface Payment {
  id: string; planId: string; amountPaise: number; currency: string; status: string;
  invoiceNumber: string | null; couponCode: string | null; createdAt: string; paidAt: string | null;
}

export interface Conversation { id: string; consultantId: string; title: string; isBookmarked: boolean; createdAt: string; updatedAt: string }
export interface WebSource { title: string; url: string; snippet?: string }
export interface Message { id: string; role: "user" | "assistant"; content: string; createdAt: string; feedback: number; sources?: WebSource[] | null }
export interface ConversationDetail { conversation: Conversation; messages: Message[]; intake: Record<string, string> }
export interface Report { id: string; conversationId: string; consultantId: string; title: string; markdown: string; createdAt: string }

export interface Profile {
  ageGroup: string | null; stage: string | null; educationLevel: string | null; institution: string | null;
  fieldOfStudy: string | null; occupation: string | null; yearsExperience: number | null;
  city: string | null; goals: string | null; interests: string | null;
}
export interface Consent { type: string; granted: boolean; version: string; current: boolean }

export interface AppNotification { id: string; kind: string; title: string; body: string; link: string | null; createdAt: string; read: boolean }
export interface NotificationList { unread: number; items: AppNotification[] }
export interface NotificationPrefs { email: boolean; sms: boolean; push: boolean; whatsApp: boolean; smsAvailable: boolean; pushAvailable: boolean; whatsAppAvailable: boolean }
export interface IntegrationItem {
  id: string; category: string; name: string; purpose: string; priority: string; status: string; owner: string;
  envVars: string[]; link: string; note: string; configured: boolean | null; problem: string | null;
}
