namespace CertVerify.Infrastructure.Persistence;

/// <summary>
/// SQL that EF Core cannot express: the triggers for rules R5 and R6 of the ERD
/// and the limited database role the application runs as.
/// </summary>
internal static class DatabaseScripts
{
    /// <summary>The role the application should log in through. It cannot change or delete ledger rows.</summary>
    public const string AppRole = "certverify_app";

    // R5: an issued certificate cannot be changed or deleted.
    // Only Status Issued -> Revoked and UpdatedAt may change.
    public const string CreateCertificateGuard = """
        CREATE FUNCTION certificates_guard_issued() RETURNS trigger LANGUAGE plpgsql AS $$
        BEGIN
            IF TG_OP = 'DELETE' THEN
                IF OLD."Status" >= 2 THEN
                    RAISE EXCEPTION 'Issued certificate % cannot be deleted', OLD."Id";
                END IF;
                RETURN OLD;
            END IF;

            IF OLD."Status" >= 2 THEN
                IF (to_jsonb(NEW) - 'Status' - 'UpdatedAt') IS DISTINCT FROM (to_jsonb(OLD) - 'Status' - 'UpdatedAt') THEN
                    RAISE EXCEPTION 'Issued certificate % cannot be changed', OLD."Id";
                END IF;
                IF NEW."Status" <> OLD."Status" AND NOT (OLD."Status" = 2 AND NEW."Status" = 3) THEN
                    RAISE EXCEPTION 'Issued certificate % can only move to Revoked', OLD."Id";
                END IF;
            END IF;
            RETURN NEW;
        END;
        $$;

        CREATE TRIGGER certificates_guard_issued
            BEFORE UPDATE OR DELETE ON "Certificates"
            FOR EACH ROW EXECUTE FUNCTION certificates_guard_issued();
        """;

    public const string DropCertificateGuard = """
        DROP TRIGGER IF EXISTS certificates_guard_issued ON "Certificates";
        DROP FUNCTION IF EXISTS certificates_guard_issued();
        """;

    // R6: ledger rows cannot be changed or deleted, by anyone.
    public const string CreateLedgerGuard = """
        CREATE FUNCTION ledger_entries_append_only() RETURNS trigger LANGUAGE plpgsql AS $$
        BEGIN
            RAISE EXCEPTION 'Ledger entries cannot be changed or deleted';
        END;
        $$;

        CREATE TRIGGER ledger_entries_append_only
            BEFORE UPDATE OR DELETE ON "LedgerEntries"
            FOR EACH ROW EXECUTE FUNCTION ledger_entries_append_only();

        CREATE TRIGGER ledger_entries_no_truncate
            BEFORE TRUNCATE ON "LedgerEntries"
            FOR EACH STATEMENT EXECUTE FUNCTION ledger_entries_append_only();
        """;

    public const string DropLedgerGuard = """
        DROP TRIGGER IF EXISTS ledger_entries_no_truncate ON "LedgerEntries";
        DROP TRIGGER IF EXISTS ledger_entries_append_only ON "LedgerEntries";
        DROP FUNCTION IF EXISTS ledger_entries_append_only();
        """;

    // R6: check results cannot be changed either, so an old "healthy" result keeps proving what the ledger was.
    public const string CreateLedgerCheckGuard = $"""
        CREATE FUNCTION ledger_checks_append_only() RETURNS trigger LANGUAGE plpgsql AS $$
        BEGIN
            RAISE EXCEPTION 'Ledger checks cannot be changed or deleted';
        END;
        $$;

        CREATE TRIGGER ledger_checks_append_only
            BEFORE UPDATE OR DELETE ON "LedgerChecks"
            FOR EACH ROW EXECUTE FUNCTION ledger_checks_append_only();

        CREATE TRIGGER ledger_checks_no_truncate
            BEFORE TRUNCATE ON "LedgerChecks"
            FOR EACH STATEMENT EXECUTE FUNCTION ledger_checks_append_only();

        REVOKE UPDATE, DELETE, TRUNCATE ON "LedgerChecks" FROM {AppRole};
        """;

    public const string DropLedgerCheckGuard = """
        DROP TRIGGER IF EXISTS ledger_checks_no_truncate ON "LedgerChecks";
        DROP TRIGGER IF EXISTS ledger_checks_append_only ON "LedgerChecks";
        DROP FUNCTION IF EXISTS ledger_checks_append_only();
        """;

    // R6: the application role may only read and add ledger rows.
    // The role has no login; production gives a login user membership in it.
    public const string CreateAppRole = $"""
        DO $$
        BEGIN
            IF NOT EXISTS (SELECT FROM pg_roles WHERE rolname = '{AppRole}') THEN
                CREATE ROLE {AppRole} NOLOGIN;
            END IF;
        END
        $$;

        GRANT USAGE ON SCHEMA public TO {AppRole};
        GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO {AppRole};
        GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO {AppRole};
        REVOKE UPDATE, DELETE, TRUNCATE ON "LedgerEntries" FROM {AppRole};
        REVOKE INSERT, UPDATE, DELETE, TRUNCATE ON "__EFMigrationsHistory" FROM {AppRole};

        ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO {AppRole};
        ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT USAGE, SELECT ON SEQUENCES TO {AppRole};
        """;

    // The role is shared by every database on the server, so it is not dropped here.
    public const string DropAppRoleGrants = $"""
        ALTER DEFAULT PRIVILEGES IN SCHEMA public REVOKE SELECT, INSERT, UPDATE, DELETE ON TABLES FROM {AppRole};
        ALTER DEFAULT PRIVILEGES IN SCHEMA public REVOKE USAGE, SELECT ON SEQUENCES FROM {AppRole};
        REVOKE ALL ON ALL TABLES IN SCHEMA public FROM {AppRole};
        REVOKE ALL ON ALL SEQUENCES IN SCHEMA public FROM {AppRole};
        REVOKE USAGE ON SCHEMA public FROM {AppRole};
        """;
}
