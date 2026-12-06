# Orbital — SFS community flight deck

A responsive, static community-project landing page. The visual direction takes broad inspiration from polished space-game landing pages; the branding, copy, and original 2D vector launch art are not Team Curiosity assets and do not represent an official SFS release. Includes a persistent optional warm “Night light” toggle and responsive, readable text sizing.

## Run locally

From this directory:

```sh
python3 -m http.server 4173 --bind 0.0.0.0
```

Then open `http://localhost:4173` for a source preview without a build step. For a production build (including Vercel), run:

```sh
npm ci
npm run build
```

Vite writes the deployable site to `dist/`.

## Accuracy note

“2027” is presented as a design concept only. The actual Windows package is the experimental Spaceflight Simulator 1.6.00.16 community build. Android is separately published and the LAN server remains experimental. The page links to project release notes and guides rather than implying an official sequel or release date.
