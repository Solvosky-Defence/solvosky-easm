import { Outlet } from 'react-router'
import { AuthHero } from './AuthHero'

/**
 * Frame for sign-in, activation and (later) password-reset pages, for both the customer portal and the CPanel.
 * Always the brand look – dark backdrop, white card – whatever theme the user picked inside the app:
 * `dark` sets the dark tokens for the backdrop, `theme-light` resets them to light for the card.
 */
export function AuthLayout() {
  return (
    <div className="dark relative min-h-screen overflow-hidden bg-[#070708] text-foreground">
      {/* Backdrop: soft red glow and diagonal brand stripes in the corners */}
      <div
        className="pointer-events-none absolute inset-0 bg-[radial-gradient(ellipse_at_30%_45%,color-mix(in_oklab,var(--brand)_16%,transparent),transparent_60%)]"
        aria-hidden="true"
      />
      {/* Moving grid and a slow scan beam (stop when the user prefers reduced motion) */}
      <div
        className="auth-anim auth-grid pointer-events-none absolute inset-0 opacity-[0.07]"
        aria-hidden="true"
      />
      <div
        className="auth-anim auth-scanline pointer-events-none absolute inset-x-0 top-0 h-40"
        aria-hidden="true"
      />
      <div
        className="pointer-events-none absolute -left-40 -top-28 h-48 w-[26rem] -rotate-[35deg] bg-gradient-to-r from-brand to-[#8f0d13] opacity-90"
        aria-hidden="true"
      />
      <div
        className="pointer-events-none absolute -left-32 top-10 h-2 w-[20rem] -rotate-[35deg] bg-brand/60"
        aria-hidden="true"
      />
      <div
        className="pointer-events-none absolute -bottom-24 -right-24 h-56 w-[30rem] -rotate-[35deg] bg-gradient-to-r from-[#8f0d13] to-brand opacity-90"
        aria-hidden="true"
      />

      <div className="relative mx-auto grid min-h-screen max-w-[1440px] items-center gap-6 px-4 py-10 lg:grid-cols-[1.1fr_1fr] lg:px-10">
        <div className="relative hidden h-[min(90vh,820px)] pl-6 lg:block xl:pl-10">
          <AuthHero />
        </div>

        <main className="flex justify-center lg:justify-end">
          <div className="theme-light w-full max-w-[540px] rounded-[28px] bg-card px-6 py-9 text-card-foreground shadow-[0_30px_80px_-20px_rgba(0,0,0,0.8)] ring-1 ring-black/5 sm:px-12 sm:py-12">
            <BrandHeader />
            <Outlet />
          </div>
        </main>
      </div>

      <p className="absolute inset-x-0 bottom-3 text-center text-[11px] text-white/40">
        © {new Date().getFullYear()} SolvoSky · Protected by Cloudflare Turnstile
      </p>
    </div>
  )
}

function BrandHeader() {
  return (
    <div className="mb-8 flex items-center justify-center gap-3 sm:gap-4">
      <img
        src="/brand/solvosky-light-icon.png"
        alt=""
        draggable={false}
        className="h-12 w-auto sm:h-[60px]"
      />
      <p className="text-[30px] font-black leading-none tracking-tight text-[#0a0a0b] sm:text-[40px]">
        SOLVO<span className="text-brand">SKY</span>
      </p>
    </div>
  )
}
