# Aster website

The landing page for Aster: Vite, React, TypeScript, Tailwind v4 and shadcn/ui (Base UI, preset `b2FuHi30iG`).

```powershell
npm install
npm run dev      # local preview
npm run build    # static site in dist/
npm run lint
```

- `src/components/island/`: the live island demo. `island-store.tsx` holds its state and actions, `island.tsx` renders it, and `island.css` carries the morph, the app's spring curves and the real sizes from `IslandView.xaml`.
- `src/sections/`: the page, one file per section.
- `public/tabs/`: real captures of the four tabs from the app.
- `public/art/`: album covers for the demo, cropped from a public-domain photo by Bob Wick, BLM.

Add more shadcn components with `npx shadcn@latest add <name>`.
