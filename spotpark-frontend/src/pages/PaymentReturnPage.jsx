import { useEffect, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { paymentService, PAYMENT_STATUS } from '../services/paymentService';
import { getApiError } from '../utils/apiError';
import { formatDateTime } from '../utils/time';
import Icon from '../components/Icon';
import '../styles/auth.css';

const POLL_INTERVAL_MS = 3000;
const MAX_ATTEMPTS = 10; // ~30 s — the gateway notification may arrive a bit after the redirect

const formatMoney = (value) =>
  `${Number(value).toLocaleString('pl-PL', { minimumFractionDigits: 2, maximumFractionDigits: 2 })} zł`;

/** The payment gateway sends the user back to /payments/return?paymentId={id}. */
export default function PaymentReturnPage() {
  const [searchParams] = useSearchParams();
  const paymentId = searchParams.get('paymentId');

  const [payment, setPayment] = useState(null);
  const [errors, setErrors] = useState([]);
  const [timedOut, setTimedOut] = useState(false);
  const [round, setRound] = useState(0); // bump to start polling again

  useEffect(() => {
    if (!paymentId) return undefined;
    let cancelled = false;
    let timer;

    const check = async (attempt) => {
      try {
        const data = await paymentService.get(paymentId);
        if (cancelled) return;
        setPayment(data);
        setErrors([]);
        if (data.status === PAYMENT_STATUS.Pending) {
          if (attempt < MAX_ATTEMPTS) timer = setTimeout(() => check(attempt + 1), POLL_INTERVAL_MS);
          else setTimedOut(true);
        }
      } catch (err) {
        if (!cancelled) setErrors(getApiError(err, 'Nie udało się sprawdzić płatności.').messages);
      }
    };
    check(1);

    return () => {
      cancelled = true;
      clearTimeout(timer);
    };
  }, [paymentId, round]);

  const checkAgain = () => {
    setTimedOut(false);
    setRound((r) => r + 1);
  };

  let content;
  if (!paymentId) {
    content = <Result icon="info" tone="error" title="Brak identyfikatora płatności" text="Ten adres nie zawiera numeru płatności." />;
  } else if (errors.length) {
    content = <Result icon="info" tone="error" title="Nie udało się sprawdzić płatności" text={errors.join(' ')} onRetry={checkAgain} />;
  } else if (!payment) {
    content = <Result spinner title="Sprawdzamy płatność…" text="To potrwa tylko chwilę." />;
  } else if (payment.status === PAYMENT_STATUS.Completed) {
    content = (
      <Result
        icon="check"
        tone="success"
        title="Opłacono, rezerwacja potwierdzona"
        text={`Zapłacono ${formatMoney(payment.amount)}${payment.paidAt ? ` · ${formatDateTime(payment.paidAt)}` : ''}. Szczegóły znajdziesz w swoich rezerwacjach.`}
      />
    );
  } else if (payment.status === PAYMENT_STATUS.Pending) {
    content = timedOut ? (
      <Result
        icon="clock"
        tone="warning"
        title="Płatność jeszcze nie dotarła"
        text="Potwierdzenie z bramki może przyjść z opóźnieniem. Sprawdź ponownie za chwilę albo zajrzyj do swoich rezerwacji."
        onRetry={checkAgain}
      />
    ) : (
      <Result spinner title="Czekamy na potwierdzenie płatności…" text="Bramka płatności potwierdza transakcję. Nie zamykaj tej strony." />
    );
  } else if (payment.status === PAYMENT_STATUS.Failed) {
    content = (
      <Result
        icon="close"
        tone="error"
        title="Płatność nieudana"
        text="Rezerwacja czeka na płatność jeszcze przez kilka minut — możesz zapłacić ponownie w swoich rezerwacjach."
      />
    );
  } else {
    content = <Result icon="info" tone="warning" title="Płatność została zwrócona" text="Środki wróciły na Twoje konto." />;
  }

  return (
    <div className="auth-screen">
      <div className="auth-box auth-box-center">
        {content}
        <div className="auth-actions">
          <Link to="/dashboard" className="btn btn-primary auth-submit">Moje rezerwacje</Link>
          <Link to="/" className="btn btn-outline auth-secondary">Szukaj kolejnego miejsca</Link>
        </div>
      </div>
    </div>
  );
}

function Result({ icon, tone, title, text, spinner = false, onRetry }) {
  return (
    <>
      {spinner ? (
        <div className="spinner" aria-hidden="true" />
      ) : (
        <span className={`auth-big-icon result-${tone}`}><Icon name={icon} size={30} strokeWidth={2.4} /></span>
      )}
      <h1>{title}</h1>
      <p className="auth-lead">{text}</p>
      {onRetry && (
        <button type="button" className="btn btn-outline auth-secondary" onClick={onRetry}>Sprawdź ponownie</button>
      )}
    </>
  );
}
