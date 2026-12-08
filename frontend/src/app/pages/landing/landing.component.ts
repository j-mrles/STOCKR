import { CommonModule } from '@angular/common';
import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PublicFooterComponent } from '../../shared/public-chrome/public-footer.component';
import { PublicHeaderComponent } from '../../shared/public-chrome/public-header.component';

@Component({
  standalone: true,
  selector: 'app-landing',
  templateUrl: './landing.component.html',
  styleUrls: ['../public/public-sections.scss', './landing.component.scss'],
  imports: [CommonModule, RouterLink, PublicHeaderComponent, PublicFooterComponent]
})
export class LandingComponent {}
