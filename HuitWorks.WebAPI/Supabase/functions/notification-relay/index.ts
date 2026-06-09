import { serve } from "https://deno.land/std@0.224.0/http/server.ts";

/* =====================================================
 🧩 ENV CHECKER & DEBUG LOGGER
===================================================== */
const SB_URL = Deno.env.get("SB_URL") ?? "";
const SB_SERVICE_ROLE_KEY = Deno.env.get("SB_SERVICE_ROLE_KEY") ?? "";

console.log("🔧 ENV DEBUG REPORT:");
console.log("  SB_URL =", SB_URL ? SB_URL : "❌ MISSING");
console.log(
  "  SB_SERVICE_ROLE_KEY =",
  SB_SERVICE_ROLE_KEY ? SB_SERVICE_ROLE_KEY.slice(0, 10) + "..." : "❌ MISSING",
);

if (!SB_URL || !SB_SERVICE_ROLE_KEY) {
  console.error("❌ Missing required environment variables (SB_URL / SB_SERVICE_ROLE_KEY)");
}

/* =====================================================
 📦 PAYLOAD TYPE
===================================================== */
type NotificationPayload = {
  notification_id?: string;
  user_id?: string;
  title?: string;
  body?: string;
  type?: string;
};

/* =====================================================
 🚀 MAIN HANDLER
===================================================== */
serve(async (req) => {
  try {
    // Only allow POST
    if (req.method !== "POST") {
      return new Response(JSON.stringify({ error: "Method not allowed" }), {
        status: 405,
        headers: { "Content-Type": "application/json" },
      });
    }

    // Parse JSON body
    let payload: NotificationPayload;
    try {
      payload = await req.json();
    } catch {
      return new Response(JSON.stringify({ error: "Invalid JSON payload" }), {
        status: 400,
        headers: { "Content-Type": "application/json" },
      });
    }

    const { notification_id, user_id, title, body, type } = payload;

    // Validate required fields
    if (!notification_id || !user_id || !title || !body) {
      return new Response(
        JSON.stringify({
          error: "Missing required fields: notification_id, user_id, title, body",
        }),
        { status: 400, headers: { "Content-Type": "application/json" } },
      );
    }

    console.log("📩 Received payload:", payload);

    /* =====================================================
     🔗 Send to Supabase REST API
    ===================================================== */
    // 📨 Gửi POST tới Supabase REST API
    const response = await fetch(`${SB_URL}/rest/v1/notifications_realtime`, {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        apikey: SB_SERVICE_ROLE_KEY,
        Authorization: `Bearer ${SB_SERVICE_ROLE_KEY}`,
        Prefer: "return=representation",
      },
      body: JSON.stringify({
        // id: notification_id, ❌ Bỏ dòng này đi
        user_id,
        title,
        body,
        type: type ?? "general",
      }),
    });


    if (!response.ok) {
      const errorText = await response.text();
      console.error("❌ Failed to insert notification:", errorText);
      return new Response(
        JSON.stringify({
          success: false,
          error: "Insert failed in notifications_realtime",
          detail: errorText,
        }),
        { status: 500, headers: { "Content-Type": "application/json" } },
      );
    }

    // ✅ Insert success
    const result = await response.json();
    console.log("✅ Notification inserted:", result);

    return new Response(JSON.stringify({ success: true, data: result }), {
      status: 200,
      headers: { "Content-Type": "application/json" },
    });
  } catch (err) {
    console.error("🔥 Unexpected error:", err);
    return new Response(
      JSON.stringify({
        success: false,
        error: "Internal Server Error",
        detail: String(err),
      }),
      { status: 500, headers: { "Content-Type": "application/json" } },
    );
  }
});
