import { Link } from 'react-router'

/** Sign-in form with MFA, first-login password change and password reset are built in Phase B (B13). */
export function LoginPage() {
  return (
    <div className="space-y-3">
      <h1 className="font-display text-xl font-bold">Sign in</h1>
      <p className="text-sm text-muted-foreground">
        Secure sign-in (email, password and MFA) is added in Phase B. During development, open the
        workspace or the Super Admin Panel directly.
      </p>
      <div className="flex gap-3 pt-1 text-sm">
        <Link to="/app" className="text-primary hover:underline">
          Workspace
        </Link>
        <Link to="/admin" className="text-primary hover:underline">
          Super Admin Panel
        </Link>
      </div>
    </div>
  )
}
