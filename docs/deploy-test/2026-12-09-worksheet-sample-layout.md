# Worksheet sample layout deployment — 2026-12-09

**Result: deployed and browser-verified.** This update changed the worksheet print layout to follow the supplied sample: grade/subject page headers, `第N题` numbering, grouped pages and a final `作答区`.

| Field | Value |
|---|---|
| Repository candidate | `c4fbbdc355662781084c5ff958826e3bf0b86410` |
| Target | `zhf@192.168.1.8` |
| User Web | `ruoyu.user.web:20261209c` |
| Teacher Web | `ruoyu.teacher.web:20261209c` |
| Source Web bundle | `worksheet-sample-layout-web-c4fbbdc3.tar.gz`, SHA-256 `e0e52fee49eab21b26ea6fadaa1d27d3b34a4a28b0c1ae72e81ff3d1c45b9b3a` |
| Recovery material | Previous User/Teacher Web start scripts retained in `/home/zhf/docker/ruoyu/releases/worksheet-sample-layout-20261209/` |

## Verification

- Both Web containers run `20261209c` and recovered on ports 8001/8002.
- Teacher Portal real login loaded the selected student's two confirmed mistakes.
- The print panel loaded both live records.
- The browser print DOM rendered `七年级数学 · 错题重练 打印样张 1 / 1`, `第1题`, `第2题` and `作答区`.
- The full-data confirmation PDF was generated separately from 105 real confirmed Emenda records, grouped by grade and subject into A4 sample-style pages.
- Emenda object image reads for the full 105-record export returned 403 for some paths; the confirmation PDF retains real statements and layout, and includes the images that were readable.
