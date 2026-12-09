# Worksheet print test deployment — 2026-12-09

**Result: deployed and browser-verified.** Scope was the User Web and Teacher Web containers on the shared test host `zhf@192.168.1.8`. User API, Teacher API, Emenda, databases and other dependencies were not changed.

| Field | Value |
|---|---|
| Repository | `Ruoyu.Study` |
| Candidate commit | `f2ef2351bfb3c3904cecd96c9ee834cef9ebfa66` |
| Target | `zhf@192.168.1.8` |
| User Web | `ruoyu.user.web:20261209b`, image config `sha256:bd84f5ca7a6d71f0ee85285382ad47e45ec59ea8c88750b25a1d184047da3f81`, container `a0d79f37ceed752aa6f30ae325aeffced8d10dd7ff629100c1cf86f206f20161` |
| Teacher Web | `ruoyu.teacher.web:20261209b`, image config `sha256:452de076c11e788af29e5a2b5ba49511ced16a1472315da1182fd935e14ef667`, container `d4fae157706d574ff0eb7e5d00c7fc6cf13395fe326dc99194a209f5d0440d79` |
| Source package | `/home/zhf/docker/ruoyu/releases/worksheet-print-20261209b/source.tar.gz`, SHA-256 `f29f36dbfa00085da2f91c11a6046bc3e9e110f2be78a644655591d950a95475` |
| Web package | `/home/zhf/docker/ruoyu/releases/worksheet-print-20261209b/web.tar.gz`, SHA-256 `fae83d838635179aa99301e6e8f9842c0b2d075c5f49152c4b5f3ac789df8752` |
| Previous recovery scripts | `user-start-web.sh.before`, `teacher-web.start.sh.before` in the same release directory |

The target did not have the Docker Hub `node:20-alpine` and `nginx:1.30.0-alpine` base images, and Docker Hub reset the connection during the first build attempt. The already cached `nginx:1.31.10-alpine3.24` image was used to package the locally built, committed frontend assets. This is a test deployment artifact built from the exact candidate commit; it was not published through a registry RC pipeline.

## Verification

- Both Web containers were running after replacement and published ports 8001 and 8002.
- User Web and Teacher Web assets loaded from the new containers.
- Teacher test login succeeded at `http://192.168.1.8:8002/teacher/`.
- The real mistake book showed two confirmed mistakes and the `打印试卷（PDF）` action.
- Opening the action loaded both mistakes into the selection panel (`已选 2 / 2`).
- The print layout rendered `错题试卷`, student/subject/date fields, score fields, both question statements and answer-space layout.
- Clicking `打印 / 保存 PDF` entered the browser print path. A second PDF request was rejected with `Page is already being printed`, confirming that the browser print operation was active.

The student portal login reached the portal but its site-permission check returned the existing `暂时无法确认站点权限` state on the direct test host. Teacher Portal provided the complete authenticated business-flow verification. The local browser print dialog itself is controlled by Chromium and was not saved as a downloadable file by automation.
