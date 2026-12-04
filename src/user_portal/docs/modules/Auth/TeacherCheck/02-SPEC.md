# Teacher membership on the student portal

The student BFF checks Teaching Staff membership using the authenticated identity during login, session restoration and before learner operations. Existing student associations do not grant teachers access to student features.

The authenticated `GET /api/auth/check-teacher` returns `isTeacher` and `studentPortalEnabled` for the current account. A teacher requires the explicit student portal grant and a linked learner to use the student workspace. An unavailable or malformed upstream response returns 503. Password and SMS sign-in use the same routing decision. See the [portal authentication contract](../../../../../ruoyu.common/docs/bff-shared/PortalAuthBff.md).
