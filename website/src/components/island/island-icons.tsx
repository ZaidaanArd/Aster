import type { SVGProps } from "react"

// The island's own glyphs, drawn to match the app (not the page's icon set).
type P = SVGProps<SVGSVGElement>
const base = { viewBox: "0 0 24 24", "aria-hidden": true } as const

const stroke = {
  fill: "none",
  stroke: "currentColor",
  strokeWidth: 1.8,
} as const

export const IPlay = (p: P) => (
  <svg {...base} {...p}>
    <path
      d="M8.5 5.8v12.4c0 .8.9 1.3 1.6.9l9.6-6.2a1 1 0 0 0 0-1.8L10.1 4.9c-.7-.4-1.6.1-1.6.9z"
      fill="currentColor"
    />
  </svg>
)
export const IPause = (p: P) => (
  <svg {...base} {...p}>
    <rect x="6.5" y="5" width="4" height="14" rx="1.3" fill="currentColor" />
    <rect x="13.5" y="5" width="4" height="14" rx="1.3" fill="currentColor" />
  </svg>
)
export const IPrev = (p: P) => (
  <svg {...base} {...p}>
    <path d="M6.5 6v12" {...stroke} strokeLinecap="round" />
    <path
      d="M18 6.9v10.2a.8.8 0 0 1-1.2.7L9.3 12.7a.8.8 0 0 1 0-1.4l7.5-5.1a.8.8 0 0 1 1.2.7z"
      {...stroke}
      strokeLinejoin="round"
    />
  </svg>
)
export const INext = (p: P) => (
  <svg {...base} {...p}>
    <path d="M17.5 6v12" {...stroke} strokeLinecap="round" />
    <path
      d="M6 6.9v10.2a.8.8 0 0 0 1.2.7l7.5-5.1a.8.8 0 0 0 0-1.4L7.2 6.2a.8.8 0 0 0-1.2.7z"
      {...stroke}
      strokeLinejoin="round"
    />
  </svg>
)
export const IMusic = (p: P) => (
  <svg {...base} {...p}>
    <g {...stroke} strokeLinecap="round" strokeLinejoin="round">
      <path d="M9 17.5V6.2l10-2v11" />
      <circle cx="6.6" cy="17.6" r="2.4" />
      <circle cx="16.6" cy="15.3" r="2.4" />
    </g>
  </svg>
)
export const ICamera = (p: P) => (
  <svg {...base} {...p}>
    <g {...stroke} strokeLinejoin="round">
      <path d="M4 8.5h3.2l1.6-2.3h6.4l1.6 2.3H20v10H4z" />
      <circle cx="12" cy="13.2" r="3.2" />
    </g>
  </svg>
)
export const IFolder = (p: P) => (
  <svg {...base} {...p}>
    <path
      d="M3.8 6.5v11.8h16.4V9H11.3L9.4 6.5z"
      {...stroke}
      strokeLinejoin="round"
    />
  </svg>
)
export const ITimer = (p: P) => (
  <svg {...base} {...p}>
    <g {...stroke} strokeLinecap="round">
      <circle cx="12" cy="13.5" r="7" />
      <path d="M12 13.5V10M9.8 3.5h4.4" />
    </g>
  </svg>
)
export const ISpeaker = (p: P) => (
  <svg {...base} {...p}>
    <g {...stroke} strokeLinecap="round" strokeLinejoin="round">
      <path d="M4 9.5h3.4L12 6v12l-4.6-3.5H4z" />
      <path d="M15.5 9.4a3.6 3.6 0 0 1 0 5.2M18 7a7 7 0 0 1 0 10" />
    </g>
  </svg>
)
export const IWifi = (p: P) => (
  <svg {...base} {...p}>
    <g {...stroke} strokeLinecap="round">
      <path d="M3.5 9.6a12 12 0 0 1 17 0M6.6 12.7a7.6 7.6 0 0 1 10.8 0M9.6 15.7a3.3 3.3 0 0 1 4.8 0" />
    </g>
    <circle cx="12" cy="18.6" r="1.2" fill="currentColor" />
  </svg>
)
export const IBolt = (p: P) => (
  <svg {...base} {...p}>
    <path
      d="M13.2 2.5 5.8 13.4h5.1l-1 8.1 7.4-10.9h-5.1z"
      fill="currentColor"
    />
  </svg>
)
export const IClose = (p: P) => (
  <svg {...base} {...p}>
    <path
      d="M7 7l10 10M17 7 7 17"
      fill="none"
      stroke="currentColor"
      strokeWidth="2"
      strokeLinecap="round"
    />
  </svg>
)

export const IDownload = (p: P) => (
  <svg {...base} {...p}>
    <path
      d="M12 5v10m-4.5-4.5L12 15l4.5-4.5M6 19h12"
      {...stroke}
      strokeWidth="2"
      strokeLinecap="round"
      strokeLinejoin="round"
    />
  </svg>
)
export const IRuler = (p: P) => (
  <svg {...base} {...p}>
    <path
      d="M3.5 15.5 15.5 3.5l5 5-12 12zM7 12l2 2m1-5 2 2m1-5 2 2"
      {...stroke}
      strokeLinecap="round"
      strokeLinejoin="round"
    />
  </svg>
)

export const IFile = (p: P) => (
  <svg {...base} {...p}>
    <g {...stroke} strokeLinejoin="round">
      <path d="M6.5 3.5h7l4 4v13h-11z" />
      <path d="M13.5 3.5v4h4" />
    </g>
  </svg>
)
export const ILink = (p: P) => (
  <svg {...base} {...p}>
    <g {...stroke} strokeLinecap="round">
      <path d="M10.2 13.8a3.6 3.6 0 0 0 5.1 0l3.2-3.2a3.6 3.6 0 0 0-5.1-5.1l-1.1 1.1" />
      <path d="M13.8 10.2a3.6 3.6 0 0 0-5.1 0l-3.2 3.2a3.6 3.6 0 0 0 5.1 5.1l1.1-1.1" />
    </g>
  </svg>
)
export const IText = (p: P) => (
  <svg {...base} {...p}>
    <g {...stroke} strokeLinecap="round" strokeLinejoin="round">
      <path d="M5 6.5V5h14v1.5M12 5v14M9.5 19h5" />
    </g>
  </svg>
)
export const IKeys = (p: P) => (
  <svg {...base} {...p}>
    <g {...stroke} strokeLinecap="round" strokeLinejoin="round">
      <rect x="3" y="6.5" width="18" height="11" rx="2.5" />
      <path d="M7 10.5h.01M10.3 10.5h.01M13.7 10.5h.01M17 10.5h.01M8 14h8" />
    </g>
  </svg>
)
export const IEquals = (p: P) => (
  <svg {...base} {...p}>
    <path
      d="M6.5 9.5h11M6.5 14.5h11"
      {...stroke}
      strokeWidth="2"
      strokeLinecap="round"
    />
  </svg>
)
export const IArrowDown = (p: P) => (
  <svg {...base} {...p}>
    <path
      d="M12 4.5v14m-5-5 5 5 5-5"
      {...stroke}
      strokeWidth="2.1"
      strokeLinecap="round"
      strokeLinejoin="round"
    />
  </svg>
)

export function Ring({ className, r }: { className: string; r: number }) {
  return (
    <svg viewBox="0 0 30 30" className={className} aria-hidden="true">
      <circle className="ai-ring-track" cx="15" cy="15" r={r} />
      <circle className="ai-ring-bar" cx="15" cy="15" r={r} pathLength={100} />
    </svg>
  )
}
