import { Routes } from '@angular/router';
import { authGuard, guestGuard } from './core/guards';
import { Login } from './features/auth/login';
import { Profile } from './features/auth/profile';
import { Register } from './features/auth/register';
import { FindHelp } from './features/find-help/find-help';
import { ResourceDetails } from './features/find-help/resource-details';
import { Home } from './features/home/home';
import { NotFound } from './features/not-found';

// Every page of the app and its address. Guards (core/guards.ts) protect member/admin pages.
export const routes: Routes = [
  { path: '', component: Home, title: 'Sahyog' },
  { path: 'find', component: FindHelp, title: 'Find Help - Sahyog' },
  { path: 'find/:id', component: ResourceDetails, title: 'Item - Sahyog' },
  { path: 'login', component: Login, canActivate: [guestGuard], title: 'Log in - Sahyog' },
  { path: 'register', component: Register, canActivate: [guestGuard], title: 'Join Sahyog' },
  { path: 'profile', component: Profile, canActivate: [authGuard], title: 'My profile - Sahyog' },
  { path: '**', component: NotFound, title: 'Page not found - Sahyog' },
];
