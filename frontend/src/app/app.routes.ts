import { Routes } from '@angular/router';
import { Home } from './features/home/home';
import { NotFound } from './features/not-found';

// Every page of the app and its address. Guards (core/guards.ts) protect member/admin pages.
export const routes: Routes = [
  { path: '', component: Home, title: 'Sahyog' },
  { path: '**', component: NotFound, title: 'Page not found - Sahyog' },
];
