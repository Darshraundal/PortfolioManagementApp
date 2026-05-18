import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { OverlapAnalysisComponent } from './overlap-analysis.component';

const routes: Routes = [{ path: '', component: OverlapAnalysisComponent }];

@NgModule({
  imports: [RouterModule.forChild(routes)],
  exports: [RouterModule]
})
export class OverlapAnalysisRoutingModule {}
