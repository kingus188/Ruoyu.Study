using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace QuantumZhou.Identity.Database.Migrations
{
    public partial class FixTimestampColumnTypes : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("ALTER TABLE accounts ALTER COLUMN id TYPE uuid USING id::uuid");
            migrationBuilder.Sql("ALTER TABLE accounts ALTER COLUMN is_active TYPE boolean USING (is_active != 0)");
            migrationBuilder.Sql("ALTER TABLE accounts ALTER COLUMN created_at TYPE timestamptz USING created_at::timestamptz");
            migrationBuilder.Sql("ALTER TABLE accounts ALTER COLUMN last_login_at TYPE timestamptz USING last_login_at::timestamptz");
            migrationBuilder.Sql("ALTER TABLE accounts ALTER COLUMN total_login_count TYPE integer");

            migrationBuilder.Sql("ALTER TABLE password_credentials ALTER COLUMN id TYPE uuid USING id::uuid");
            migrationBuilder.Sql("ALTER TABLE password_credentials ALTER COLUMN account_id TYPE uuid USING account_id::uuid");
            migrationBuilder.Sql("ALTER TABLE password_credentials ALTER COLUMN created_at TYPE timestamptz USING created_at::timestamptz");

            migrationBuilder.Sql("ALTER TABLE user_logins ALTER COLUMN id TYPE uuid USING id::uuid");
            migrationBuilder.Sql("ALTER TABLE user_logins ALTER COLUMN account_id TYPE uuid USING account_id::uuid");

            migrationBuilder.Sql("ALTER TABLE refresh_tokens ALTER COLUMN id TYPE uuid USING id::uuid");
            migrationBuilder.Sql("ALTER TABLE refresh_tokens ALTER COLUMN account_id TYPE uuid USING account_id::uuid");
            migrationBuilder.Sql("ALTER TABLE refresh_tokens ALTER COLUMN expires_at TYPE timestamptz USING expires_at::timestamptz");
            migrationBuilder.Sql("ALTER TABLE refresh_tokens ALTER COLUMN is_revoked TYPE boolean USING (is_revoked != 0)");
            migrationBuilder.Sql("ALTER TABLE refresh_tokens ALTER COLUMN created_at TYPE timestamptz USING created_at::timestamptz");

            migrationBuilder.Sql("ALTER TABLE app_registrations ALTER COLUMN id TYPE uuid USING id::uuid");
            migrationBuilder.Sql("ALTER TABLE app_registrations ALTER COLUMN is_active TYPE boolean USING (is_active != 0)");
            migrationBuilder.Sql("ALTER TABLE app_registrations ALTER COLUMN created_at TYPE timestamptz USING created_at::timestamptz");
            migrationBuilder.Sql("ALTER TABLE app_registrations ALTER COLUMN callback_expires_at TYPE timestamptz USING callback_expires_at::timestamptz");

            migrationBuilder.Sql("ALTER TABLE security_keys ALTER COLUMN id TYPE uuid USING id::uuid");
            migrationBuilder.Sql("ALTER TABLE security_keys ALTER COLUMN is_active TYPE boolean USING (is_active != 0)");
            migrationBuilder.Sql("ALTER TABLE security_keys ALTER COLUMN created_at TYPE timestamptz USING created_at::timestamptz");
            migrationBuilder.Sql("ALTER TABLE security_keys ALTER COLUMN expires_at TYPE timestamptz USING expires_at::timestamptz");

            migrationBuilder.Sql("ALTER TABLE otps ALTER COLUMN id TYPE uuid USING id::uuid");
            migrationBuilder.Sql("ALTER TABLE otps ALTER COLUMN expires_at TYPE timestamptz USING expires_at::timestamptz");
            migrationBuilder.Sql("ALTER TABLE otps ALTER COLUMN lockout_until TYPE timestamptz USING lockout_until::timestamptz");
            migrationBuilder.Sql("ALTER TABLE otps ALTER COLUMN created_at TYPE timestamptz USING created_at::timestamptz");

            migrationBuilder.Sql("ALTER TABLE login_attempts ALTER COLUMN id TYPE uuid USING id::uuid");
            migrationBuilder.Sql("ALTER TABLE login_attempts ALTER COLUMN last_attempt_at TYPE timestamptz USING last_attempt_at::timestamptz");
            migrationBuilder.Sql("ALTER TABLE login_attempts ALTER COLUMN lockout_until TYPE timestamptz USING lockout_until::timestamptz");

            migrationBuilder.Sql("ALTER TABLE login_histories ALTER COLUMN id TYPE uuid USING id::uuid");
            migrationBuilder.Sql("ALTER TABLE login_histories ALTER COLUMN account_id TYPE uuid USING account_id::uuid");
            migrationBuilder.Sql("ALTER TABLE login_histories ALTER COLUMN created_at TYPE timestamptz USING created_at::timestamptz");

            migrationBuilder.Sql("ALTER TABLE audit_logs ALTER COLUMN id TYPE uuid USING id::uuid");
            migrationBuilder.Sql("ALTER TABLE audit_logs ALTER COLUMN actor_id TYPE uuid USING actor_id::uuid");
            migrationBuilder.Sql("ALTER TABLE audit_logs ALTER COLUMN created_at TYPE timestamptz USING created_at::timestamptz");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("ALTER TABLE accounts ALTER COLUMN id TYPE TEXT USING id::TEXT");
            migrationBuilder.Sql("ALTER TABLE accounts ALTER COLUMN is_active TYPE INTEGER USING (CASE WHEN is_active THEN 1 ELSE 0 END)");
            migrationBuilder.Sql("ALTER TABLE accounts ALTER COLUMN created_at TYPE TEXT USING created_at::TEXT");
            migrationBuilder.Sql("ALTER TABLE accounts ALTER COLUMN last_login_at TYPE TEXT USING last_login_at::TEXT");
            migrationBuilder.Sql("ALTER TABLE accounts ALTER COLUMN total_login_count TYPE INTEGER");

            migrationBuilder.Sql("ALTER TABLE password_credentials ALTER COLUMN id TYPE TEXT USING id::TEXT");
            migrationBuilder.Sql("ALTER TABLE password_credentials ALTER COLUMN account_id TYPE TEXT USING account_id::TEXT");
            migrationBuilder.Sql("ALTER TABLE password_credentials ALTER COLUMN created_at TYPE TEXT USING created_at::TEXT");

            migrationBuilder.Sql("ALTER TABLE user_logins ALTER COLUMN id TYPE TEXT USING id::TEXT");
            migrationBuilder.Sql("ALTER TABLE user_logins ALTER COLUMN account_id TYPE TEXT USING account_id::TEXT");

            migrationBuilder.Sql("ALTER TABLE refresh_tokens ALTER COLUMN id TYPE TEXT USING id::TEXT");
            migrationBuilder.Sql("ALTER TABLE refresh_tokens ALTER COLUMN account_id TYPE TEXT USING account_id::TEXT");
            migrationBuilder.Sql("ALTER TABLE refresh_tokens ALTER COLUMN expires_at TYPE TEXT USING expires_at::TEXT");
            migrationBuilder.Sql("ALTER TABLE refresh_tokens ALTER COLUMN is_revoked TYPE INTEGER USING (CASE WHEN is_revoked THEN 1 ELSE 0 END)");
            migrationBuilder.Sql("ALTER TABLE refresh_tokens ALTER COLUMN created_at TYPE TEXT USING created_at::TEXT");

            migrationBuilder.Sql("ALTER TABLE app_registrations ALTER COLUMN id TYPE TEXT USING id::TEXT");
            migrationBuilder.Sql("ALTER TABLE app_registrations ALTER COLUMN is_active TYPE INTEGER USING (CASE WHEN is_active THEN 1 ELSE 0 END)");
            migrationBuilder.Sql("ALTER TABLE app_registrations ALTER COLUMN created_at TYPE TEXT USING created_at::TEXT");
            migrationBuilder.Sql("ALTER TABLE app_registrations ALTER COLUMN callback_expires_at TYPE TEXT USING callback_expires_at::TEXT");

            migrationBuilder.Sql("ALTER TABLE security_keys ALTER COLUMN id TYPE TEXT USING id::TEXT");
            migrationBuilder.Sql("ALTER TABLE security_keys ALTER COLUMN is_active TYPE INTEGER USING (CASE WHEN is_active THEN 1 ELSE 0 END)");
            migrationBuilder.Sql("ALTER TABLE security_keys ALTER COLUMN created_at TYPE TEXT USING created_at::TEXT");
            migrationBuilder.Sql("ALTER TABLE security_keys ALTER COLUMN expires_at TYPE TEXT USING expires_at::TEXT");

            migrationBuilder.Sql("ALTER TABLE otps ALTER COLUMN id TYPE TEXT USING id::TEXT");
            migrationBuilder.Sql("ALTER TABLE otps ALTER COLUMN expires_at TYPE TEXT USING expires_at::TEXT");
            migrationBuilder.Sql("ALTER TABLE otps ALTER COLUMN lockout_until TYPE TEXT USING lockout_until::TEXT");
            migrationBuilder.Sql("ALTER TABLE otps ALTER COLUMN created_at TYPE TEXT USING created_at::TEXT");

            migrationBuilder.Sql("ALTER TABLE login_attempts ALTER COLUMN id TYPE TEXT USING id::TEXT");
            migrationBuilder.Sql("ALTER TABLE login_attempts ALTER COLUMN last_attempt_at TYPE TEXT USING last_attempt_at::TEXT");
            migrationBuilder.Sql("ALTER TABLE login_attempts ALTER COLUMN lockout_until TYPE TEXT USING lockout_until::TEXT");

            migrationBuilder.Sql("ALTER TABLE login_histories ALTER COLUMN id TYPE TEXT USING id::TEXT");
            migrationBuilder.Sql("ALTER TABLE login_histories ALTER COLUMN account_id TYPE TEXT USING account_id::TEXT");
            migrationBuilder.Sql("ALTER TABLE login_histories ALTER COLUMN created_at TYPE TEXT USING created_at::TEXT");

            migrationBuilder.Sql("ALTER TABLE audit_logs ALTER COLUMN id TYPE TEXT USING id::TEXT");
            migrationBuilder.Sql("ALTER TABLE audit_logs ALTER COLUMN actor_id TYPE TEXT USING actor_id::TEXT");
            migrationBuilder.Sql("ALTER TABLE audit_logs ALTER COLUMN created_at TYPE TEXT USING created_at::TEXT");
        }
    }
}
