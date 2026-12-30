const PATHS = {
  home: "M4 11l8-7 8 7v8a1 1 0 0 1-1 1h-4v-6H9v6H5a1 1 0 0 1-1-1z",
  bell: "M6 16V11a6 6 0 0 1 12 0v5l1.5 2h-15zM10 21h4",
  restore: "M9 14L4 9l5-5M4 9h10a5.5 5.5 0 0 1 0 11h-4",
  board: "M4 5h16v14H4zM12 5v14M4 11h8M12 14h8",
  settings: "M4 7h9M17 7h3M4 17h3M11 17h9M15 4.5a2.5 2.5 0 1 0 0 5 2.5 2.5 0 0 0 0-5zM9 14.5a2.5 2.5 0 1 0 0 5 2.5 2.5 0 0 0 0-5z",
  user: "M12 12a4 4 0 1 0 0-8 4 4 0 0 0 0 8zM5 20c.5-3.5 3.5-5 7-5s6.5 1.5 7 5",
  repeat: "M4 12a8 8 0 0 1 13.7-5.6L20 8.5M20 4v4.5h-4.5M20 12a8 8 0 0 1-13.7 5.6L4 15.5M4 20v-4.5h4.5",
  calendar: "M5 6h14v14H5zM5 10h14M9 3.5V7M15 3.5V7",
  gift: "M4 9h16v4H4zM6 13v7h12v-7M12 9v11M12 9C9 9 7.5 7.8 7.5 6.3S9.5 4 12 9c2.5-5 4.5-4.2 4.5-2.7S15 9 12 9z",
  wallet: "M4 7h14a2 2 0 0 1 2 2v9a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1zM4 7l11-3v3M16 13.5h.01",
  folder: "M4 6h5.5l2 2H20v11H4z",
  hammer: "M13.5 6.5L16 4l4 4-2.5 2.5zM15 9L5.5 18.5a1.4 1.4 0 0 1-2-2L13 7",
  briefcase: "M4 8h16v11H4zM9 8V5h6v3M4 13h16",
  cart: "M3 4h2.5l2 11h10l2-8H6.2M9 19.5h.01M16.5 19.5h.01",
  heart: "M12 20s-7.5-4.6-7.5-10A4 4 0 0 1 12 7.5 4 4 0 0 1 19.5 10c0 5.4-7.5 10-7.5 10z",
  star: "M12 4l2.5 5.2 5.5.8-4 4 1 5.7-5-2.8-5 2.8 1-5.7-4-4 5.5-.8z",
  car: "M4 16v-4l2-5h12l2 5v4zM4 12h16M7 16v2.5M17 16v2.5",
  flag: "M6 21V4h12l-2.5 4L18 12H6",
  note: "M4 20l1-4L16 5l3 3L8 19zM14 7l3 3",
  palette: "M12 4a8 8 0 1 0 0 16c1.5 0 2-1 1.5-2-.6-1.3.3-2.5 1.7-2.5H17a3 3 0 0 0 3-3C20 7.5 16.5 4 12 4zM8 11h.01M11 8h.01M15 9h.01",
  globe: "M12 4a8 8 0 1 0 0 16 8 8 0 0 0 0-16zM4 12h16M12 4c3 3 3 13 0 16M12 4c-3 3-3 13 0 16",
  clock: "M12 4a8 8 0 1 0 0 16 8 8 0 0 0 0-16zM12 8v4l3 2",
  mail: "M4 6h16v12H4zM4 7l8 6 8-6",
  spark: "M11 4l1.8 5.2L18 11l-5.2 1.8L11 18l-1.8-5.2L4 11l5.2-1.8zM18.5 15.5v5M16 18h5",
  download: "M12 4v11M7 10.5l5 5 5-5M5 20h14",
  plus: "M12 5v14M5 12h14",
  check: "M5 12.5l4.5 4.5L19 7.5",
  back: "M15 5l-7 7 7 7",
  forward: "M9 5l7 7-7 7",
  arrow: "M4 12h15M13 6l6 6-6 6",
  close: "M6 6l12 12M18 6L6 18",
  trash: "M5 7h14M10 7V4.5h4V7M7 7l1 13h8l1-13",
  more: "M6 12h.01M12 12h.01M18 12h.01",
  search: "M11 5a6 6 0 1 0 0 12 6 6 0 0 0 0-12zM15.5 15.5L20 20",
} as const;

export type IconName = keyof typeof PATHS;

export function isIconName(value: string): value is IconName {
  return value in PATHS;
}

export function Icon({ name, size = 22 }: { name: IconName; size?: number }) {
  return (
    <svg className="icon" width={size} height={size} viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth={name === "more" ? 3 : 1.7} strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
      <path d={PATHS[name]} />
    </svg>
  );
}
