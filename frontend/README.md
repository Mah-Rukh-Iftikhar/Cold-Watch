# ColdWatch Frontend

Initialize the web application (React + Vite or Angular) in this directory.

- Configure the API base URL via environment variables (do not commit `.env.local`).
- Add `node_modules/` and `dist/` only locally (already excluded by the root `.gitignore`).

## Run

```
npm install
npm run dev
```

Copy `.env.example` to `.env.local` first.

Demo mode (`VITE_MOCK=true`): sign in as admin, operator or regionalmanager with any password.
For the real API, set `VITE_MOCK=false` and restart. The backend runs on port 5057.
