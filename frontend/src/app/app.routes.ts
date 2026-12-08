import { Routes } from '@angular/router';

import { HomeComponent } from './pages/home/home.component';
import { LoginComponent } from './pages/login/login.component';
import { RegisterComponent } from './pages/register/register.component';
import { LandingComponent } from './pages/landing/landing.component';
import { AnalyticsComponent } from './pages/analytics/analytics.component';
import { NewsComponent } from './pages/news/news.component';
import { PortfolioComponent } from './pages/portfolio/portfolio.component';
import { SettingsComponent } from './pages/settings/settings.component';
import { TradingComponent } from './pages/trading/trading.component';
import { LearnComponent } from './pages/learn/learn.component';
import { ApprovalsComponent } from './pages/approvals/approvals.component';
import { FeaturesComponent } from './pages/features/features.component';
import { AiEngineComponent } from './pages/ai-engine/ai-engine.component';
import { MetricsComponent } from './pages/metrics/metrics.component';
import { authGuard } from './core/auth/auth.guard';
import { noAuthGuard } from './core/auth/no-auth.guard';

export const routes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    component: LandingComponent
  },
  {
    path: 'features',
    component: FeaturesComponent
  },
  {
    path: 'ai-engine',
    component: AiEngineComponent
  },
  {
    path: 'metrics',
    component: MetricsComponent
  },
  {
    path: 'login',
    component: LoginComponent,
    canActivate: [noAuthGuard]
  },
  {
    path: 'register',
    component: RegisterComponent,
    canActivate: [noAuthGuard]
  },
  {
    path: 'home',
    component: HomeComponent,
    canActivate: [authGuard]
  },
  {
    path: 'analytics',
    component: AnalyticsComponent,
    canActivate: [authGuard]
  },
  {
    path: 'news',
    component: NewsComponent,
    canActivate: [authGuard]
  },
  {
    path: 'portfolio',
    component: PortfolioComponent,
    canActivate: [authGuard]
  },
  {
    path: 'trading',
    component: TradingComponent,
    canActivate: [authGuard]
  },
  {
    path: 'settings',
    component: SettingsComponent,
    canActivate: [authGuard]
  },
  {
    path: 'learn',
    component: LearnComponent,
    canActivate: [authGuard]
  },
  {
    path: 'approvals',
    component: ApprovalsComponent,
    canActivate: [authGuard]
  },
  {
    path: '**',
    redirectTo: ''
  }
];


