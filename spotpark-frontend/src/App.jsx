import { Routes, Route } from 'react-router-dom';
import Navbar from './components/Navbar';
import ProtectedRoute from './components/ProtectedRoute';
import HomePage from './pages/HomePage';
import LoginPage from './pages/LoginPage';
import RegisterPage from './pages/RegisterPage';
import ParkingSpotDetailPage from './pages/ParkingSpotDetailPage';
import DashboardPage from './pages/DashboardPage';
import AddParkingSpotPage from './pages/AddParkingSpotPage';
import BecomeOwnerPage from './pages/BecomeOwnerPage';
import PaymentReturnPage from './pages/PaymentReturnPage';
import TermsPage from './pages/TermsPage';
import ScrollToTop from './components/ScrollToTop';

export default function App() {
  return (
    <>
      <ScrollToTop />
      <Navbar />
      <main className="main-content">
        <Routes>
          <Route path="/" element={<HomePage />} />
          <Route path="/login" element={<LoginPage />} />
          <Route path="/register" element={<RegisterPage />} />
          <Route path="/regulamin" element={<TermsPage />} />
          <Route path="/parking-spots/:id" element={<ParkingSpotDetailPage />} />

          {/* Owner role required (POST /api/parking-spots); drivers are offered "Zostań właścicielem". */}
          <Route path="/parking-spots/new" element={
            <ProtectedRoute role="Owner"><AddParkingSpotPage /></ProtectedRoute>
          } />
          <Route path="/zostan-wlascicielem" element={
            <ProtectedRoute><BecomeOwnerPage /></ProtectedRoute>
          } />
          <Route path="/dashboard" element={
            <ProtectedRoute><DashboardPage /></ProtectedRoute>
          } />
          {/* The payment gateway sends the user back here: /payments/return?paymentId={id} */}
          <Route path="/payments/return" element={
            <ProtectedRoute><PaymentReturnPage /></ProtectedRoute>
          } />
        </Routes>
      </main>
    </>
  );
}
