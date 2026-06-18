interface Props {
  size?: number;
}

export default function HomeSyncIcon({ size = 32 }: Props) {
  return (
    <svg
      width={size}
      height={size}
      viewBox="0 0 100 100"
      fill="none"
      xmlns="http://www.w3.org/2000/svg"
    >
      <defs>
        <linearGradient id="hs-grad" x1="0%" y1="0%" x2="100%" y2="100%">
          <stop offset="0%" stopColor="#8b5cf6" />
          <stop offset="100%" stopColor="#06b6d4" />
        </linearGradient>
        <filter id="hs-glow">
          <feGaussianBlur stdDeviation="2.5" result="blur" />
          <feMerge>
            <feMergeNode in="blur" />
            <feMergeNode in="SourceGraphic" />
          </feMerge>
        </filter>
      </defs>

      {/* Casa */}
      <path
        d="M50 18 L16 46 L24 46 L24 82 L76 82 L76 46 L84 46 Z"
        stroke="url(#hs-grad)"
        strokeWidth="5"
        strokeLinecap="round"
        strokeLinejoin="round"
        filter="url(#hs-glow)"
      />

      {/* Seta cima (sync) */}
      <path
        d="M36 57 C36 44 48 38 58 44 L58 38 L70 50 L58 58 L58 52 C50 46 40 50 40 57 Z"
        fill="#06b6d4"
        filter="url(#hs-glow)"
      />

      {/* Seta baixo (sync) */}
      <path
        d="M64 63 C64 76 52 82 42 76 L42 82 L30 70 L42 62 L42 68 C50 74 60 70 60 63 Z"
        fill="#8b5cf6"
        filter="url(#hs-glow)"
      />
    </svg>
  );
}
