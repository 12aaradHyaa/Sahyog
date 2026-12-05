# Sahyog frontend

Angular 22 + Bootstrap 5. See `../docs/architecture.md` (Frontend section) for the folder layout.

- `npm start`: development server on http://localhost:4200 (needs the API on http://localhost:5213; `/api` is forwarded by `proxy.conf.json`)
- `npm run build`: production build into `dist/frontend/browser`
- `npm test -- --watch=false`: unit tests
