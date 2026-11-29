const paths = {
  film: "M3 7h18v13H3z M3 7l4-4h14l-4 4 M8 3l4 4 M14 3l4 4",
  ticket: "M3 7h18v3a2 2 0 0 0 0 4v3H3v-3a2 2 0 0 0 0-4z M15 7v2 M15 11v2 M15 15v2",
  admin: "M4 6h16 M4 12h16 M4 18h16 M8 3v6 M16 9v6 M10 15v6",
  user: "M8 8a4 4 0 1 0 8 0 4 4 0 0 0-8 0 M5 21v-2a5 5 0 0 1 5-5h4a5 5 0 0 1 5 5v2",
  arrow: "M4 12h15 M13 6l6 6-6 6",
  back: "M20 12H5 M11 6l-6 6 6 6",
  calendar: "M5 5h14a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V7a2 2 0 0 1 2-2 M7 3v4 M17 3v4 M3 10h18",
  clock: "M22 12a10 10 0 1 1-20 0 10 10 0 0 1 20 0 M12 6v6l4 2",
  grid: "M4 4h6v6H4z M14 4h6v6h-6z M4 14h6v6H4z M14 14h6v6h-6z",
  cube: "M12 2l9 5v10l-9 5-9-5V7z M3 7l9 5 9-5 M12 12v10",
  card: "M4 5h16a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V7a2 2 0 0 1 2-2 M2 10h20 M6 15h4",
  check: "m5 12 5 5L20 7",
  close: "M6 6l12 12 M18 6 6 18",
  copy: "M8 8h12v13H8z M16 8V3H3v13h5",
  accessible: "M12 3a1 1 0 1 0 0 2 1 1 0 0 0 0-2 M11 7l1 7h5l3 5 M12 10h4 M9 11a5 5 0 1 0 7 7",
} as const;

export function Icon({ name }: { name: keyof typeof paths }) {
  return (
    <svg className="icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8"
      strokeLinecap="round" strokeLinejoin="round" aria-hidden="true" focusable="false">
      <path d={paths[name]} />
    </svg>
  );
}
