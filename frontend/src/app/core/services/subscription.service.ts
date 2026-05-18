import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';

export interface SubscriptionStatus {
  plan: 'FREE' | 'PRO';
  status: string;
  startDate: string | null;
  endDate: string | null;
}

export interface CreateOrderResult {
  orderId: string;
  amount: number;
  currency: string;
  keyId: string;
}

export interface VerifyPaymentRequest {
  razorpayPaymentId: string;
  razorpayOrderId: string;
  razorpaySignature: string;
}

export interface VerifyPaymentResult {
  token: string;
  fullName: string;
  email: string;
  subscriptionPlan: 'FREE' | 'PRO';
  endDate: string | null;
}

@Injectable({ providedIn: 'root' })
export class SubscriptionService {
  private base = environment.apiUrl;

  constructor(private http: HttpClient) {}

  getStatus(): Observable<SubscriptionStatus> {
    return this.http.get<SubscriptionStatus>(`${this.base}/subscription/status`);
  }

  createOrder(): Observable<CreateOrderResult> {
    return this.http.post<CreateOrderResult>(`${this.base}/subscription/create-order`, {});
  }

  verifyPayment(request: VerifyPaymentRequest): Observable<VerifyPaymentResult> {
    return this.http.post<VerifyPaymentResult>(`${this.base}/subscription/verify`, request);
  }

  cancel(): Observable<{ message: string }> {
    return this.http.post<{ message: string }>(`${this.base}/subscription/cancel`, {});
  }
}
