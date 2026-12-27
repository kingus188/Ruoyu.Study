# Student reminders (催一下)

A teacher sends a student a short reminder, with a link straight to the unfinished task, from the
teacher's own WeChat or Messages. The portal only writes the text and opens the app: nothing is sent by a
server, no backend endpoint is called, and no data is written. Students sign in with their usual
account; WeChat sign-in is not involved.

## Entry points and when the button shows

| Where | Shows when | Link opens |
|---|---|---|
| 日常 → 背单词, each student row | The student has a plan and today's check-in is still `pending` | 日常 → 背单词 |
| 日常 → 听课文, each student row | Tracking has started and today has not passed (more than the row's `goalMs`, currently ten minutes) | 日常 → 听课文 |
| 作业 → a normal homework card, and the 作业详情 footer | Status is 1 (waiting for the student) | That homework's detail |
| 作业 → 打卡详情, beside the selected student's calendar summary | Today is inside the task window and not checked in | The student's 作业 page |

Students without a plan, already finished today, or outside a check-in window get no button. A check-in
link carries no homework id: the teacher side only knows the batch's representative id, not the
student's own homework id, so the student lands on their homework list, where the task is under 待提交.

## Text

The text speaks to the student by full name and ends with the link. Rules live in
`frontend/src/utils/nudge.ts`, one builder per entry point; a builder returning `null` hides the button.

- 背单词: 连续 N 天未完成 (N ≥ 3, the same run as the roster reminder) → 昨天未完成 → 今天还没完成;
  a review backlog adds “还有 X 个单词待复习”.
- 听课文: 近 7 天没听 → today's minutes so far → not started today. Each text asks for the row's `goalMs`
  (“10 分钟” or “7 分 30 秒”), retaining fractional seconds when present. Positive listening under a minute is described as 已听不足 1 分钟.
- Normal homework: past the deadline → 截止今天 / 明天 / M月D日 HH:mm → no deadline.
- Check-in: today's task title with days done so far (`actualDays/requiredDays`).

## Sending

The browser decides; see `@shared/utils/shareText` and `@shared/utils/shareActions`.

| Environment | Detection | On 催一下 |
|---|---|---|
| WeChat / WeCom in-app browser | User agent contains `MicroMessenger` | Bottom panel with the text, a hint to paste it back in the student's chat, and 复制文案 only (WeChat blocks jumps to other apps); after copying, toast “已复制，回到聊天粘贴即可” |
| Phone or tablet browser | iOS/iPadOS or Android user agent | Bottom panel: 发微信 (copy, then open `weixin://`; if the page is still in front after 2 s, a toast says to open WeChat by hand), 发信息 on iOS / 发短信 on Android (`sms:` with the body pre-filled, no recipient), 更多 (system share sheet, only when `navigator.share` exists), 复制文案 |
| Computer | Anything else | Copy, toast “已复制，切到微信粘贴即可” |

The bottom panel names the student and what the reminder is about (背单词 / 听课文 / 作业提醒), and shows the
text as a message bubble with the link on one shortened line underneath; the whole text, link included, is
what gets copied or sent. The panel's main action spans the full width, and the other ways to send share one
row of icon tiles below it. From 560px wide (tablets, or a computer whose copy failed) the panel floats as a
centered card.

Copying on a computer happens on the 催一下 click; inside WeChat and in phone browsers it happens on the
panel's button, so the teacher sees the text first. Copying tries a selection-based copy inside the click first (some in-app browsers reject the async
Clipboard API) and then the Clipboard API. If both fail, the panel opens with the text selectable by
hand. The system share sheet and Clipboard API need HTTPS; over plain HTTP only the selection copy and
the 发微信 / 发短信 buttons are available.

## 今天已催

After a copy or a send, the button reads 今天已催 and can still be pressed again. Marks live only in this
browser's `localStorage` (`teacherNudgeMarks:<teacher account>`), keyed by entry point, student and
homework, and reset at Beijing midnight. Another device or another teacher does not see them, and a
mark does not prove the message was actually sent. There is no batch reminder.

## Links

`@shared/utils/studentLink` builds `<origin>/?go=vocabulary|listening|homework&student=<id>[&id=<homeworkId>]`.
The student portal is served at `/` on the same origin as `/teacher/` (the convention `portalSwitch`
already relies on), so no configuration is needed. Landing behavior is in the
[student frontend spec](../../../user_portal/frontend/docs/frontend-spec.md#teacher-reminder-links).

## Verification

```bash
node --test tests/frontend/teacher-nudge.test.cjs
NODE_PATH=<playwright runtime> node tests/frontend/teacher-nudge.browser.cjs
NODE_PATH=<playwright runtime> node tests/frontend/student-reminder-link.browser.cjs
```

The unit test covers every text rule, the link format, environment detection for iOS, iPadOS, Android,
WeChat, WeCom and computers, the SMS body separator and the daily marks. The browser tests run the real
builds against synthetic fixtures. Opening WeChat or Messages, the share sheet and copying inside the
real WeChat app need a physical iPhone and Android phone.
