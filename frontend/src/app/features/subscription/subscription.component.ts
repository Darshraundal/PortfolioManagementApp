import { Component, OnInit } from '@angular/core';
import { SubscriptionService, SubscriptionStatus } from '../../core/services/subscription.service';
import { AuthService } from '../../core/services/auth.service';

declare const Razorpay: any;

@Component({
  selector: 'app-subscription',
  standalone: false,
  templateUrl: './subscription.component.html',
  styleUrl: './subscription.component.scss'
})
export class SubscriptionComponent implements OnInit {
  status: SubscriptionStatus | null = null;
  isLoading = true;
  isCreatingOrder = false;
  isCancelling = false;
  showCancelConfirm = false;
  successMessage = '';
  errorMessage = '';

  readonly features = [
    { label: 'Portfolio tracking',     free: true,  pro: true  },
    { label: 'Dashboard & charts',     free: true,  pro: true  },
    { label: 'MF Calculators',         free: true,  pro: true  },
    { label: 'CAS PDF import',         free: true,  pro: true  },
    { label: 'Overlap Analysis',       free: false, pro: true  },
    { label: 'AI Insights (50/month)', free: false, pro: true  },
  ];

  constructor(
    private subscriptionService: SubscriptionService,
    private authService: AuthService
  ) {}

  ngOnInit(): void {
    this.loadStatus();
  }

  loadStatus(): void {
    this.isLoading = true;
    this.subscriptionService.getStatus().subscribe({
      next: (s) => { this.status = s; this.isLoading = false; },
      error: () => { this.isLoading = false; }
    });
  }

  get isPro(): boolean {
    return this.authService.isPro();
  }

  get endDateFormatted(): string {
    if (!this.status?.endDate) return '';
    return new Date(this.status.endDate).toLocaleDateString('en-IN', {
      day: 'numeric', month: 'long', year: 'numeric'
    });
  }

  subscribeToPro(): void {
    this.isCreatingOrder = true;
    this.errorMessage = '';
    this.successMessage = '';

    this.subscriptionService.createOrder().subscribe({
      next: (order) => {
        this.isCreatingOrder = false;
        this.openRazorpayCheckout(order);
      },
      error: (err) => {
        this.isCreatingOrder = false;
        this.errorMessage = err.error?.message ?? 'Failed to create order. Please try again.';
      }
    });
  }

  private openRazorpayCheckout(order: { orderId: string; amount: number; currency: string; keyId: string }): void {
    const user = this.authService.getCurrentUser();

    const options = {
      key: order.keyId,
      amount: order.amount,
      currency: order.currency,
      name: 'FolioTrack',
      description: 'PRO Subscription — 1 Month',
      order_id: order.orderId,
      handler: (response: { razorpay_payment_id: string; razorpay_order_id: string; razorpay_signature: string }) => {
        this.verifyPayment(response);
      },
      prefill: { name: user?.fullName ?? '', email: user?.email ?? '' },
      theme: { color: '#1565C0' },
      modal: { ondismiss: () => { this.errorMessage = 'Payment cancelled.'; } }
    };

    try {
      const rzp = new Razorpay(options);
      rzp.on('payment.failed', (response: any) => {
        this.errorMessage = response.error?.description ?? 'Payment failed. Please try again.';
      });
      rzp.open();
    } catch {
      this.errorMessage = 'Razorpay checkout is unavailable. Please refresh and try again.';
    }
  }

  private verifyPayment(response: { razorpay_payment_id: string; razorpay_order_id: string; razorpay_signature: string }): void {
    this.subscriptionService.verifyPayment({
      razorpayPaymentId: response.razorpay_payment_id,
      razorpayOrderId: response.razorpay_order_id,
      razorpaySignature: response.razorpay_signature
    }).subscribe({
      next: (result) => {
        this.authService.updateSession({
          token: result.token,
          fullName: result.fullName,
          email: result.email,
          subscriptionPlan: result.subscriptionPlan
        });
        const expiry = result.endDate
          ? new Date(result.endDate).toLocaleDateString('en-IN', { day: 'numeric', month: 'long', year: 'numeric' })
          : '';
        this.successMessage = `You are now a PRO member! Access expires on ${expiry}.`;
        this.loadStatus();
      },
      error: (err) => {
        this.errorMessage = err.error?.message ?? 'Payment verification failed. Contact support with your payment ID.';
      }
    });
  }

  cancelSubscription(): void {
    this.isCancelling = true;
    this.subscriptionService.cancel().subscribe({
      next: (res) => {
        this.isCancelling = false;
        this.showCancelConfirm = false;
        this.successMessage = res.message;
        this.loadStatus();
      },
      error: () => {
        this.isCancelling = false;
        this.errorMessage = 'Failed to cancel. Please try again.';
      }
    });
  }
}
