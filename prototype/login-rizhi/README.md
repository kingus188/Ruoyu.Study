# Rizhi sign-in page prototype

- [Open the prototype](index.html)

A standalone sign-in page for the student and teacher portals. It is one HTML file with inline CSS and JavaScript and no build step. Fonts load from Google Fonts; without network access the page falls back to system serif and sans-serif faces. Production applications are unchanged.

## Preview

Open `index.html` directly, or serve the repository root:

```sh
python3 -m http.server 8391 --bind 127.0.0.1
```

Then open `http://127.0.0.1:8391/prototype/login-rizhi/`.

## Design direction

The page takes its idea from the platform name. 日知 comes from 《论语·子张》: “日知其所亡，月无忘其所能” — each day, learn what you lack; each month, keep what you have learned. That maps onto the product: the mistake notebook records what a student does not yet know, and review keeps what they have learned. The verse is set vertically in the sky with a cinnabar 若愚 seal, like the inscription on a scroll painting.

The background is a generated blue-green landscape (青绿山水) drawn on a canvas:

- **Real time of day.** The sky, sun, moon and stars follow the viewer's clock. The moon shows the real lunar phase. The header dial labels the hour with the twelve 时辰. Dragging it scrubs through the day, and 回到此刻 returns to now.
- **Solar term.** The current 节气 sets the season: falling petals in spring, fireflies on summer nights and seeds drifting by day, falling leaves in autumn, and snow from 小雪 to 大寒, heavier around 大雪 and 大寒.
- **Quiet life.** Mist drifts between the ridges, a fishing boat crosses the lake, birds pass by day and a shooting star sometimes crosses the night sky. The lake reflects the landscape with ripple distortion and light under the sun or moon. Tapping the water makes a ripple and tapping the sky releases a bird.
- **Opening.** The landscape spreads out from the far peak like ink on rice paper, the ridges rise in order, the verse appears character by character and the seal stamps last.

On desktop, a frosted rice-paper panel floats on the right. On phones, the landscape fills the top of the screen and the panel rises over the lake as a sheet. Light and dark themes are both supported; dark mode dims the landscape. With reduced motion turned on, the page shows a still landscape and skips the animations.

## Mapping to the current product

| Prototype element | Product fact it represents |
| --- | --- |
| 学生 / 老师 switch | Students and teachers sign in to separate portals (User Portal and Teacher Portal). The switch only shows both variants on one page; a production build would show one variant per portal. |
| Rotating headline and 换一句 | The login quote pool ([ADR-0030](../../docs/adr/0030-portal-hosted-administration.md)). The student default line is the current default. The other lines are examples. 换一句 is a prototype extra; the portal picks one line per visit. |
| 密码登录 / 验证码登录 | Password sign-in and optional SMS sign-in (`smsLoginEnabled`). The 原型演示 menu can hide SMS sign-in. |
| 正在恢复登录 | Automatic session restore. Start it from the 原型演示 menu. |
| No registration link | Schools or the platform provision accounts. The note under the button tells people to ask a teacher or administrator. |
| 今日一词 | Shows the platform's English-learning purpose. The twenty words are local sample content, not data from the vocabulary service. |
| Success state | Students go to the mistake notebook, matching the current landing page. Teachers go to their workspace. |

## Simulated behavior

Nothing contacts a server. Any account and password sign in. Any 11-digit mobile number starting with 1 can receive a code, and any six digits are accepted. Turn on 下次登录返回错误 in 原型演示 to see the failure message. The 山水季节 menu overrides the solar-term season. Word pronunciation uses the browser's speech synthesis where available.

## Verification

Checked in Chromium at 1440×900, 1280×720, 390×844 and 360×740, in light and dark themes and at several hours, with no console errors and no horizontal overflow. The interaction walkthrough covered role switching, method switching, empty-field validation, the SMS code countdown, the busy state, success and return, the failure message, the phone time dial and the word card flip.
