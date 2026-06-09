/**
 * Minimal JS client that listens to Supabase Realtime for new chat messages.
 *
 * 1. npm install @supabase/supabase-js
 * 2. node supabase-realtime-subscriber.js
 */
import { createClient } from '@supabase/supabase-js';

const supabaseUrl = process.env.SUPABASE_URL ?? 'https://YOUR-PROJECT.supabase.co';
const anonKey = process.env.SUPABASE_ANON_KEY ?? 'public-anon-key';

const supabase = createClient(supabaseUrl, anonKey, {
  realtime: {
    params: { eventsPerSecond: 5 },
  },
});

const conversationId = process.env.CONVERSATION_ID ?? 'demo-conv-1';

supabase
  .channel(`messages-${conversationId}`)
  .on(
    'postgres_changes',
    {
      event: 'INSERT',
      schema: 'public',
      table: 'messages',
      filter: `conversation_id=eq.${conversationId}`,
    },
    payload => {
      console.log('New message from Supabase:', payload.new);
    },
  )
  .subscribe(status => {
    console.log('Realtime status:', status);
  });

async function sendSampleMessage() {
  await fetch('https://YOUR-API-URL/api/messages/send', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({
      conversationId,
      senderId: 'demo-user',
      content: `Xin chào lúc ${new Date().toISOString()}`,
    }),
  });
}

sendSampleMessage().catch(console.error);
