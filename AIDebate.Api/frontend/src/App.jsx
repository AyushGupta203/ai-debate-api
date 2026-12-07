
import './App.css';
import Dashboard from './Dashboard';
import { useState, useEffect } from 'react';


function App() {
  // State variables
  const [isLogin, setIsLogin] = useState(true);
  const [name, setName] = useState('');
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [message, setMessage] = useState('');
  const [isLoading, setIsLoading] = useState(false);
  const [token, setToken] = useState(null);

  const API_BASE = 'https://d164q8ldfp3d0m.cloudfront.net/api';

  const handleSubmit = async (e) => {
    e.preventDefault();
    setIsLoading(true);
    setMessage('');

    const endpoint = isLogin ? '/User/login' : '/User/register';
    const bodyData = isLogin ? { email, password } : { name, email, password };

    try {
      const response = await fetch(`${API_BASE}${endpoint}`, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
        },
        body: JSON.stringify(bodyData),
      });

      const data = await response.json();

      if (response.ok) {
        localStorage.setItem('jwt_token', data.token);
        setToken(data.token);
        setMessage('Success! Redirecting...');
      } else {
        setMessage(data.error || 'An error occurred');
      }
    } catch (error) {
      setMessage('Failed to connect to server');
    } finally {
      setIsLoading(false);
    }
  };

  useEffect(()=>{
    const savedToken = localStorage.getItem('jwt_token');
    if(savedToken){
      setToken(savedToken);

    }
  },[]);

  const handleLogout = ()=>{
    localStorage.removeItem('jwt_token');
    setToken(null);
    setMessage('Logged out successfully');
  }
  if (token) {
  return <Dashboard token={token} onLogout={handleLogout} />;
}
  

  

  return (
    <div className="main-container">
      <div className="intro-box">
        <h2>Welcome to AI Debate Arena</h2>
        <p>
          Enter your question below. Multiple AI agents will debate and fact-check to give you an unbiased perspective.
        </p>
      </div>

      <form className="form-container" onSubmit={handleSubmit}>
        {/* Name Input (Conditional) */}
        {!isLogin && (
          <div className="input-row">
            <input
              type="text"
              placeholder="Name"
              value={name}
              onChange={(e) => setName(e.target.value)}
            />
            <div className="thought-bubble">Enter Name</div>
          </div>
        )}

        {/* Email Input */}
        <div className="input-row">
          <input
            type="email"
            placeholder="Email"
            value={email}
            onChange={(e) => setEmail(e.target.value)}
            required
          />
          <div className="thought-bubble">Enter Email</div>
        </div>

        {/* Password Input */}
        <div className="input-row">
          <input
            type="password"
            placeholder="Password"
            value={password}
            onChange={(e) => setPassword(e.target.value)}
            required
          />
          <div className="thought-bubble">Enter Password</div>
        </div>

        {/* Message Box */}
        {message && (
          <div
            className="message-box"
            style={{ color: message.includes('Success') ? 'green' : 'red' }}
          >
            {message}
          </div>
        )}

        {/* Buttons */}
        <div className="action-area">
          <button type="submit" className="submit-btn" disabled={isLoading}>
            {isLoading ? 'Please wait...' : isLogin ? 'Login' : 'Register'}
          </button>

          {/* Buttons */}
          <button
            type="button"
            className="toggle-btn"
            onClick={() => {
              setIsLogin(!isLogin);
              setMessage('');
            }}
          >
            {isLogin ? 'Want to Register?' : 'Want to Login?'}
          </button>
        </div>
      </form>
    </div>
  );
}

export default App;