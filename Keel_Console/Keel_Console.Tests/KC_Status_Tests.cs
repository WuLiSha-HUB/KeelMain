using Keel_Console;
using Xunit;

namespace Keel_Console.Tests
{
    /// <summary>
    /// 状态响应解析——详细模式开关的三种形态。
    /// </summary>
    public class KC_Status_Tests
    {
        /// <summary>
        /// 开 / 关 / 缺行——前两者取到值，第三者取不到。
        /// </summary>
        [Fact]
        public void Try_Get_Debug_Should_Parse_Three_States()
        {
            bool value;
            Assert.True(KC_Channel_Client.Try_Get_Debug("Enabled：True\nDebug：True\nCost_Ms：0\n", out value));
            Assert.True(value);

            Assert.True(KC_Channel_Client.Try_Get_Debug("Debug：False\n", out value));
            Assert.False(value);

            Assert.False(KC_Channel_Client.Try_Get_Debug("Enabled：True\nCost_Ms：0\n", out value));
        }
    }
}
