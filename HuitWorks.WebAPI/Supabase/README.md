## Realtime Notifications (Supabase Edge Function + ASP.NET Core)

### Luồng tổng quát
1. Web/App gọi API (`create-and-send`, `send-push`, `send-push-multiple`).
2. API lưu bản ghi `notifications` trong MySQL và gọi Supabase Edge Function `notification-relay`.
3. Edge Function insert vào bảng `notifications_realtime` trên Supabase.
4. Client JS/Flutter subscribe Supabase Realtime → nhận event `INSERT` ngay lập tức.

### Các endpoint cần dùng
| Endpoint | Mô tả |
| --- | --- |
| `POST /api/Notification/create-and-send` | Tạo notification mới và broadcast realtime. |
| `POST /api/Notification/send-push/{userId}` | Dùng khi đã có notification, truyền thêm `notificationId` nếu muốn update. |
| `POST /api/Notification/send-push-multiple` | Gửi hàng loạt user (mỗi user mirror độc lập). |

Body mẫu `CreateNotificationDto`:
```json
{
  "idUser": "user1",
  "title": "Hẹn phỏng vấn",
  "type": "Phỏng vấn",
  "dateTime": "2025-11-12T13:55:00Z",
  "status": "Đã gửi",
  "actionUrl": "jobconnect://interview/123",
  "isRead": 0
}
```

### Client JS subscribe
```ts
const supabase = createClient(SUPABASE_URL, SUPABASE_ANON_KEY);

supabase.channel('notifications')
  .on(
    'postgres_changes',
    { event: 'INSERT', schema: 'public', table: 'notifications_realtime' },
    payload => {
      const noti = payload.new;
      if (noti.user_id === currentUserId) {
        // hiển thị thông báo
      }
    }
  )
  .subscribe();
```

### Client Flutter (supabase_flutter)
```dart
final supabase = Supabase.instance.client;

supabase.channel('notifications')
  ..onPostgresChanges(
    event: PostgresChangeEvent.insert,
    schema: 'public',
    table: 'notifications_realtime',
    callback: (payload) {
      final data = payload.newRecord;
      if (data['user_id'] == userId) {
        // xử lý thông báo
      }
    },
  )
  ..subscribe();
```

### Lưu ý cấu hình
- `appsettings.json` → `Supabase:Url`, `Supabase:ServiceRoleKey`, `Supabase:NotificationRealtimeFunctionUrl`.
- Supabase DB: đã có bảng `notifications_realtime` và `alter publication supabase_realtime add table notifications_realtime`.
- Edge Function (`Supabase/EdgeFunctions/notification-relay/index.ts`) triển khai qua `supabase functions deploy notification-relay`.
